using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using PromptCrew.Client;
using PromptCrew.Core;

namespace PromptCrew.Tools;

public sealed record CodexPromptEvent
{
    [JsonPropertyName("hook_event_name")] public string EventName { get; init; } = "";
    [JsonPropertyName("session_id")] public string SessionId { get; init; } = "";
    [JsonPropertyName("turn_id")] public string TurnId { get; init; } = "";
    [JsonPropertyName("cwd")] public string Cwd { get; init; } = "";
    [JsonPropertyName("prompt")] public string Prompt { get; init; } = "";
    [JsonPropertyName("model")] public string Model { get; init; } = "";
}
public sealed record CodexSyncBinding
{
    public string WorkspaceRoot { get; init; } = "";
    public Guid ProjectId { get; init; }
    public Guid EmployeeId { get; init; }
    public string ApiUrl { get; init; } = "http://127.0.0.1:5283/";
    public string ConnectionFile { get; init; } = "";
    public string KeyFile { get; init; } = "";
    public string QueueDirectory { get; init; } = "";
    public int TimeoutSeconds { get; init; } = 5;
    public static CodexSyncBinding Load(string path) => JsonFile.Read<CodexSyncBinding>(path);
    public string CurrentApiUrl => ConnectionFile.Length > 0 && File.Exists(ConnectionFile)
        ? JsonFile.Read<SyncConnection>(ConnectionFile).ApiUrl : ApiUrl;
}
public sealed record SyncConnection(string ApiUrl, string KeyFile);
public sealed record SyncCapture(bool Ignored, bool Duplicate, Guid? RequestId);
public sealed record SyncReport(int Sent, int Pending, string? Error = null, Guid? LastRoundId = null);
internal sealed record QueuedPrompt(long Sequence, Guid RequestId, string EventHash, CodexPromptEvent Event,
    DateTime CapturedUtc, Guid? ChainId = null, RoundInput? FrozenInput = null);
internal sealed record SyncReceipt(string EventHash, Guid RoundId);
internal sealed record SyncProgress(Guid ChainId, Guid RoundId, int Number);

internal static class JsonFile
{
    public static T Read<T>(string path) => JsonSerializer.Deserialize<T>(File.ReadAllText(path), CrewJson.Options)
        ?? throw new InvalidDataException("The sync state file is empty: " + path);
    public static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            { JsonSerializer.Serialize(stream, value, CrewJson.Options); stream.Flush(true); }
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}

/// <summary>Archives only UserPromptSubmit text; never reads a transcript, output, or model reasoning.</summary>
public sealed class CodexTextSync
{
    private readonly CodexSyncBinding _binding;
    private readonly Func<CrewClient> _client;
    private readonly string _root;
    public CodexTextSync(CodexSyncBinding binding, Func<CrewClient>? client = null)
    {
        if (binding.ProjectId == Guid.Empty || binding.EmployeeId == Guid.Empty || binding.TimeoutSeconds is < 1 or > 30)
            throw new ArgumentException("A project, employee, and timeout of 1–30 seconds are required.");
        _root = CanonicalPath(binding.WorkspaceRoot);
        if (!Path.IsPathFullyQualified(binding.QueueDirectory) || !Path.IsPathFullyQualified(binding.KeyFile))
            throw new ArgumentException("Sync queue and key file paths must be absolute.");
        _ = CrewClient.Address(binding.ApiUrl);
        _binding = binding;
        _client = client ?? (() => new CrewClient(binding.CurrentApiUrl, () => CrewClient.ReadKeyFile(binding.KeyFile), TimeSpan.FromSeconds(binding.TimeoutSeconds)));
        foreach (var folder in new[] { "pending", "sent", "sessions" }) Directory.CreateDirectory(Path.Combine(binding.QueueDirectory, folder));
    }
    public static string CanonicalPath(string value)
    {
        if (!Path.IsPathFullyQualified(value)) throw new ArgumentException("A fully qualified workspace path is required.");
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
    }
    private static string IdentityPath(string path) => OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path;
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    public static Guid StableId(string value) => new(SHA256.HashData(Encoding.UTF8.GetBytes(value)).AsSpan(0, 16));
    private string Destination => $"{IdentityPath(_root)}|{_binding.ProjectId:D}|{_binding.EmployeeId:D}";
    private string FilePath(string folder, Guid id) => Path.Combine(_binding.QueueDirectory, folder, id.ToString("N") + ".json");
    private bool InWorkspace(string cwd)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var prefix = Path.EndsInDirectorySeparator(_root) ? _root : _root + Path.DirectorySeparatorChar;
        return cwd.Equals(_root, comparison) || cwd.StartsWith(prefix, comparison);
    }
    private async Task<FileStream> Lock(string name, CancellationToken ct)
    {
        var until = DateTime.UtcNow.AddSeconds(25);
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            try { return new(Path.Combine(_binding.QueueDirectory, name + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (DateTime.UtcNow < until) { await Task.Delay(40, ct); }
        }
    }
    private void CheckDestination()
    {
        var path = Path.Combine(_binding.QueueDirectory, "destination.json");
        if (File.Exists(path))
        {
            if (JsonFile.Read<string>(path) != Destination) throw new InvalidOperationException("This queue belongs to another project, employee, or workspace. Use a separate sync directory.");
        }
        else JsonFile.Write(path, Destination);
    }
    public async Task<SyncCapture> Capture(CodexPromptEvent input, CancellationToken ct = default)
    {
        if (input.EventName != "UserPromptSubmit" || string.IsNullOrWhiteSpace(input.Prompt)) return new(true, false, null);
        var cwd = CanonicalPath(input.Cwd);
        if (!InWorkspace(cwd)) return new(true, false, null);
        Rules.Text(input.SessionId, "Codex session ID", 200, true);
        Rules.Text(input.TurnId, "Codex turn ID", 200, true);
        Rules.Text(input.Prompt, "Codex prompt", 100000, true);
        Rules.Text(input.Model, "Codex model", 120);
        Rules.Text(cwd, "Codex directory", 4000, true);
        input = input with { Cwd = cwd, Model = input.Model ?? "" };
        // Steering can submit different user text during the same active Codex turn.
        var id = StableId("promptcrew-codex-input-v1" + JsonSerializer.Serialize(new[] { Destination, input.SessionId, input.TurnId, Hash(input.Prompt) }));
        var eventHash = Hash(JsonSerializer.Serialize(input with { Cwd = IdentityPath(cwd) }, CrewJson.Options));
        using var gate = await Lock("capture", ct);
        CheckDestination();
        var pendingPath = FilePath("pending", id); var receiptPath = FilePath("sent", id);
        var previousHash = File.Exists(receiptPath) ? JsonFile.Read<SyncReceipt>(receiptPath).EventHash
            : File.Exists(pendingPath) ? JsonFile.Read<QueuedPrompt>(pendingPath).EventHash : null;
        if (previousHash != null)
        {
            if (previousHash != eventHash) throw new InvalidOperationException("This Codex input has conflicting source metadata. The original record was preserved.");
            return new(false, true, id);
        }
        var counter = Path.Combine(_binding.QueueDirectory, "sequence.json");
        var sequence = checked((File.Exists(counter) ? JsonFile.Read<long>(counter) : 0) + 1);
        JsonFile.Write(counter, sequence);
        JsonFile.Write(pendingPath, new QueuedPrompt(sequence, id, eventHash, input, DateTime.UtcNow));
        return new(false, false, id);
    }
    public int PendingCount => Directory.EnumerateFiles(Path.Combine(_binding.QueueDirectory, "pending"), "*.json").Count();
    public async Task<SyncReport> Flush(CancellationToken ct = default)
    {
        using var gate = await Lock("flush", ct);
        using (await Lock("capture", ct)) CheckDestination();
        var sent = 0; Guid? last = null;
        try
        {
            using var api = _client();
            while (true)
            {
                var job = Directory.EnumerateFiles(Path.Combine(_binding.QueueDirectory, "pending"), "*.json")
                    .Select(JsonFile.Read<QueuedPrompt>).MinBy(j => j.Sequence);
                if (job == null) return Report(new(sent, 0, LastRoundId: last));
                var progressPath = FilePath("sessions", StableId(job.Event.SessionId));
                var progress = File.Exists(progressPath) ? JsonFile.Read<SyncProgress>(progressPath) : null;
                RoundDto? saved = null;
                if (job.FrozenInput == null)
                {
                    // Recover a committed record even if the local receipt was lost; do not invent another ID.
                    try { saved = await api.ByRequest(_binding.ProjectId, job.RequestId, ct); }
                    catch (CrewApiException e) when (e.Status == 404) { }
                    if (saved != null && (saved.Input != job.Event.Prompt || saved.EmployeeId != _binding.EmployeeId || saved.Source != EntrySource.Codex))
                        throw new InvalidOperationException("An existing request differs from this Codex input. The queued text was preserved.");
                    if (saved == null)
                    {
                        var chain = await api.SaveChain(_binding.ProjectId, null, new()
                        {
                            CreateId = StableId("promptcrew-codex-chain-v1" + JsonSerializer.Serialize(new[] { Destination, job.Event.SessionId })),
                            Name = "Codex · " + job.Event.SessionId[..Math.Min(12, job.Event.SessionId.Length)],
                            Goal = "Archive user-submitted text from one Codex conversation.",
                            AcceptanceCriteria = "Preserve the submitted text and its source IDs."
                        }, ct);
                        var input = new RoundInput
                        {
                            ClientRequestId = job.RequestId, EmployeeId = _binding.EmployeeId, Source = EntrySource.Codex,
                            Input = job.Event.Prompt, Model = job.Event.Model, Tags = ["codex-sync"],
                            ParentRoundId = progress?.ChainId == chain.Id ? progress.RoundId : null,
                            Notes = $"Imported user text from Codex. Employee metadata describes the archive destination, not instructions supplied to Codex.\nWorkspace: {job.Event.Cwd}\nSession: {job.Event.SessionId}\nTurn: {job.Event.TurnId}\nCaptured UTC: {job.CapturedUtc:O}"
                        };
                        job = job with { ChainId = chain.Id, FrozenInput = input };
                        using (await Lock("capture", ct)) JsonFile.Write(FilePath("pending", job.RequestId), job);
                    }
                }
                saved ??= (await api.SaveRound(_binding.ProjectId, job.ChainId!.Value, job.FrozenInput!, ct)).Round;
                if (progress == null || progress.ChainId != saved.ChainId || saved.Number >= progress.Number)
                    JsonFile.Write(progressPath, new SyncProgress(saved.ChainId, saved.Id, saved.Number));
                using (await Lock("capture", ct))
                {
                    JsonFile.Write(FilePath("sent", job.RequestId), new SyncReceipt(job.EventHash, saved.Id));
                    File.Delete(FilePath("pending", job.RequestId));
                }
                sent++; last = saved.Id;
            }
        }
        catch (Exception e) when (e is CrewApiException or HttpRequestException or OperationCanceledException or IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException)
        { return Report(new(sent, PendingCount, ConnectionFeedback.Describe(e, ct.IsCancellationRequested), last)); }
    }
    private SyncReport Report(SyncReport report)
    {
        JsonFile.Write(Path.Combine(_binding.QueueDirectory, "status.json"), new { updatedUtc = DateTime.UtcNow, report.Sent, report.Pending, report.Error, report.LastRoundId });
        return report;
    }
}
