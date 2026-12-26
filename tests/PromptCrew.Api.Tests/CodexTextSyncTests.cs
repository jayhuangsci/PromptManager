using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using PromptCrew.Client;
using PromptCrew.Core;
using PromptCrew.Tools;

namespace PromptCrew.Api.Tests;

public sealed class CodexTextSyncTests
{
    private static CodexPromptEvent Event(string root, string turn = "turn-one", string session = "session-one", string text = "  保留原文\nC# prompt ```code```  ") =>
        new() { EventName = "UserPromptSubmit", SessionId = session, TurnId = turn, Cwd = root, Prompt = text, Model = "codex-test" };
    private static async Task<CodexSyncBinding> Binding(CrewFixture app)
    {
        using var api = new CrewClient(app.Admin());
        var project = await api.SaveProject(null, new() { Name = "Codex archive", Goal = "Text synchronization" });
        var employee = await api.SaveEmployee(project.Id, null, new() { Name = "Codex", Role = "Input archive", Responsibilities = "Archive only", BasePrompt = "Archive metadata only; not used by Codex." });
        return new() { ProjectId = project.Id, EmployeeId = employee.Id, WorkspaceRoot = app.DirectoryPath,
            KeyFile = Path.Combine(app.DirectoryPath, "unused-test.key"), QueueDirectory = Path.Combine(app.DirectoryPath, "sync") };
    }
    [Fact]
    public async Task TextIsPreservedAndConversationsBecomeSeparateChainsWithLinkedRounds()
    {
        using var app = new CrewFixture(); var binding = await Binding(app);
        var sync = new CodexTextSync(binding, () => new(app.Admin()));
        var first = await sync.Capture(Event(app.DirectoryPath));
        Assert.Equal(1, (await sync.Flush()).Sent);
        await sync.Capture(Event(app.DirectoryPath, "turn-two"));
        await sync.Capture(Event(app.DirectoryPath, "turn-three", "another-session"));
        Assert.Equal(2, (await sync.Flush()).Sent); Assert.Equal(0, sync.PendingCount);
        using var api = new CrewClient(app.Admin()); var rows = (await api.Search(binding.ProjectId, new())).Items;
        Assert.Equal(3, rows.Length); Assert.All(rows, r => { Assert.Equal(Event(app.DirectoryPath).Prompt, r.Input); Assert.Equal(EntrySource.Codex, r.Source); Assert.Equal(RoundState.PendingOutput, r.Status); Assert.Empty(r.Results); });
        var saved = await api.ByRequest(binding.ProjectId, first.RequestId!.Value);
        Assert.Equal(2, rows.Select(x => x.ChainId).Distinct().Count());
        Assert.Single(rows, r => r.ParentRoundId == saved.Id);
        Assert.Contains("not instructions supplied to Codex", saved.Notes);
    }
    [Fact]
    public async Task CallbacksAreDeduplicatedAndDifferentTextDuringTheSameTurnIsPreserved()
    {
        using var app = new CrewFixture(); var binding = await Binding(app);
        var sync = new CodexTextSync(binding, () => new(app.Admin())); var input = Event(app.DirectoryPath);
        await sync.Capture(input); Assert.True((await sync.Capture(input)).Duplicate);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sync.Capture(input with { Model = "conflicting metadata" }));
        await sync.Capture(input with { Prompt = "Another input while the same Codex turn is running." });
        Assert.Null((await sync.Flush()).Error); Assert.True((await sync.Capture(input)).Duplicate);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sync.Capture(input with { Model = "conflicting metadata" }));
        await sync.Capture(input with { TurnId = "next-turn" }); await sync.Flush();
        using var api = new CrewClient(app.Admin()); Assert.Equal(3, (await api.Search(binding.ProjectId, new())).Total);
    }
    [Fact]
    public async Task UnrelatedDirectoriesEventsAndEmptyTextAreExcludedAndInvalidInputsCannotQueue()
    {
        using var app = new CrewFixture(); var sync = new CodexTextSync(await Binding(app), () => new(app.Admin()));
        Assert.True((await sync.Capture(Event(app.DirectoryPath) with { Cwd = app.DirectoryPath + "-different-project" })).Ignored);
        Assert.True((await sync.Capture(Event(app.DirectoryPath) with { EventName = "Stop" })).Ignored);
        Assert.True((await sync.Capture(Event(app.DirectoryPath) with { Prompt = " \n " })).Ignored);
        await Assert.ThrowsAsync<CrewException>(() => sync.Capture(Event(app.DirectoryPath) with { TurnId = "" }));
        await Assert.ThrowsAsync<CrewException>(() => sync.Capture(Event(app.DirectoryPath) with { Prompt = new string('x', 100001) }));
        Assert.Equal(0, sync.PendingCount);
    }
    [Fact]
    public async Task LostRepliesAndOfflineRestartKeepTheFrozenPayloadAndRetryTheSameRequest()
    {
        using var app = new CrewFixture(); var binding = await Binding(app);
        var fail = new FaultHandler { InnerHandler = app.Server.CreateHandler(), Offline = true };
        var sync = new CodexTextSync(binding, () => Client(fail));
        var capture = await sync.Capture(Event(app.DirectoryPath));
        Assert.NotNull((await sync.Flush()).Error); Assert.Equal(1, sync.PendingCount);
        fail = new FaultHandler { InnerHandler = app.Server.CreateHandler(), LoseReply = true };
        sync = new(binding, () => Client(fail));
        Assert.NotNull((await sync.Flush()).Error); Assert.Equal(1, sync.PendingCount);
        var frozen = File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(binding.QueueDirectory, "pending"), "*.json")));
        Assert.Contains("frozenInput", frozen);
        var restarted = new CodexTextSync(binding, () => new(app.Admin()));
        Assert.Null((await restarted.Flush()).Error); Assert.Equal(0, restarted.PendingCount);
        using var api = new CrewClient(app.Admin()); var saved = await api.ByRequest(binding.ProjectId, capture.RequestId!.Value);
        Assert.Equal(Event(app.DirectoryPath).Prompt, saved.Input);
        Assert.Equal(1, (await api.Search(binding.ProjectId, new())).Total);
    }
    [Fact]
    public async Task ParallelCaptureAndFlushProduceOneRecordPerTurn()
    {
        using var app = new CrewFixture(); var binding = await Binding(app);
        CodexTextSync Create() => new(binding, () => new(app.Admin()));
        await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Create().Capture(Event(app.DirectoryPath, "turn-" + i))));
        var flushed = await Task.WhenAll(Create().Flush(), Create().Flush());
        Assert.All(flushed, r => Assert.Null(r.Error)); Assert.Equal(8, flushed.Sum(r => r.Sent));
        using var api = new CrewClient(app.Admin()); var rows = (await api.Search(binding.ProjectId, new())).Items;
        Assert.Equal(8, rows.Length); Assert.Equal(7, rows.Count(r => r.ParentRoundId.HasValue));
    }
    [Fact]
    public async Task QueueCannotBeReboundAndProjectScopeFailuresRetainPendingText()
    {
        using var app = new CrewFixture(); var binding = await Binding(app);
        using var api = new CrewClient(app.Admin());
        var other = await api.SaveProject(null, new() { Name = "Other", Goal = "Isolation" });
        var key = await api.IssueKey(new() { Name = "Wrong project", ProjectIds = [other.Id] });
        var sync = new CodexTextSync(binding, () => new(app.WithKey(key.Token)));
        await sync.Capture(Event(app.DirectoryPath)); Assert.NotNull((await sync.Flush()).Error); Assert.Equal(1, sync.PendingCount);
        var rebound = new CodexTextSync(binding with { ProjectId = other.Id }, () => new(app.Admin()));
        await Assert.ThrowsAsync<InvalidOperationException>(() => rebound.Capture(Event(app.DirectoryPath, "another")));
        Assert.Equal(0, (await api.Search(other.Id, new())).Total);
    }
    [Fact]
    public void InstallerPreservesOtherHooksAndRepeatedInstallationDoesNotDuplicateTheHandler()
    {
        var root = Path.Combine(Path.GetTempPath(), "promptcrew-tests-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
        try
        {
            var path = Path.Combine(root, "hooks.json");
            File.WriteAllText(path, """{"description":"Keep me","hooks":{"Stop":[{"hooks":[{"type":"command","command":"existing-stop"}]}],"UserPromptSubmit":[{"hooks":[{"type":"command","command":"existing-prompt"}]}]}}""");
            CodexSyncCommands.InstallHook(path, Path.Combine(root, "capture.ps1"), Path.Combine(root, "binding.json"));
            CodexSyncCommands.InstallHook(path, Path.Combine(root, "capture.ps1"), Path.Combine(root, "binding.json"));
            var document = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal("Keep me", document["description"]!.GetValue<string>());
            Assert.Contains("existing-stop", document.ToJsonString()); Assert.Contains("existing-prompt", document.ToJsonString());
            Assert.Equal(2, document["hooks"]!["UserPromptSubmit"]!.AsArray().Count);
            File.WriteAllText(path, """{"hooks":{"UserPromptSubmit":"invalid"}}"""); var before = File.ReadAllText(path);
            Assert.Throws<InvalidDataException>(() => CodexSyncCommands.InstallHook(path, "script", "binding")); Assert.Equal(before, File.ReadAllText(path));
        }
        finally
        {
            if (!Path.GetFullPath(root).StartsWith(Path.Combine(Path.GetTempPath(), "promptcrew-tests-"), StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Unexpected test directory.");
            Directory.Delete(root, true);
        }
    }
    [Fact]
    public async Task MissingReceiptRecoversCommittedRecordAndDoesNotMoveTheSessionParentBackward()
    {
        using var app = new CrewFixture(); var binding = await Binding(app);
        var sync = new CodexTextSync(binding, () => new(app.Admin())); var input = Event(app.DirectoryPath);
        var first = await sync.Capture(input); await sync.Flush();
        await sync.Capture(input with { TurnId = "second" }); await sync.Flush();
        File.Delete(Path.Combine(binding.QueueDirectory, "sent", first.RequestId!.Value.ToString("N") + ".json"));
        await sync.Capture(input); Assert.Null((await sync.Flush()).Error);
        await sync.Capture(input with { TurnId = "third" }); await sync.Flush();
        using var api = new CrewClient(app.Admin()); var rows = (await api.Search(binding.ProjectId, new())).Items.OrderBy(r => r.Number).ToArray();
        Assert.Equal(3, rows.Length); Assert.Equal(rows[1].Id, rows[2].ParentRoundId);
    }
    private static CrewClient Client(HttpMessageHandler handler)
    {
        var http = new HttpClient(handler) { BaseAddress = new("http://localhost/") }; http.DefaultRequestHeaders.Add("X-Api-Key", CrewFixture.TestKey); return new(http);
    }
    [Fact]
    public async Task SetupCreatesAProjectScopedBindingAndReinstallPreservesTheDestination()
    {
        using var app = new CrewFixture(); using var api = new CrewClient(app.Admin());
        var connection = Path.Combine(app.DirectoryPath, "connection.json");
        File.WriteAllText(connection, JsonSerializer.Serialize(new SyncConnection("http://localhost/", Path.Combine(app.DirectoryPath, "admin.key")), CrewJson.Options));
        var state = Path.Combine(app.DirectoryPath, "installation");
        await CodexSyncCommands.Setup(api, app.DirectoryPath, connection, state, Path.Combine(app.DirectoryPath, "Tools.exe"));
        var bindingPath = Path.Combine(state, "binding.json"); var binding = CodexSyncBinding.Load(bindingPath);
        await CodexSyncCommands.Setup(api, app.DirectoryPath, connection, state, Path.Combine(app.DirectoryPath, "NewTools.exe"));
        Assert.Equal(binding.ProjectId, CodexSyncBinding.Load(bindingPath).ProjectId);
        Assert.Single(await api.Projects()); Assert.Single(await api.Employees(binding.ProjectId)); Assert.Single(await api.Keys());
        using var restricted = new CrewClient(app.WithKey(File.ReadAllText(binding.KeyFile)));
        Assert.Equal(binding.ProjectId, Assert.Single(await restricted.Projects()).Id);
        var other = await api.SaveProject(null, new() { Name = "Private other project", Goal = "Keep isolated" });
        Assert.Equal(403, (await Assert.ThrowsAsync<CrewApiException>(() => restricted.Employees(other.Id))).Status);
        Assert.DoesNotContain(File.ReadAllText(binding.KeyFile), File.ReadAllText(bindingPath));
        var hooks = File.ReadAllText(Path.Combine(app.DirectoryPath, ".codex", "hooks.json"));
        Assert.Contains("UserPromptSubmit", hooks); Assert.Contains("Sync prompt to PromptCrew", hooks); Assert.Contains("async", hooks);
    }
    private sealed class FaultHandler : DelegatingHandler
    {
        public bool Offline { get; set; }
        public bool LoseReply { get; set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (Offline) throw new HttpRequestException("Service is offline.");
            var response = await base.SendAsync(request, ct);
            if (LoseReply && request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath.EndsWith("/rounds"))
            { response.Dispose(); throw new HttpRequestException("Reply was lost after commit."); }
            return response;
        }
    }
}
