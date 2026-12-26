using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PromptCrew.Client;
using PromptCrew.Core;

namespace PromptCrew.Tools;

public static class CodexSyncCommands
{
    public static async Task<int> Run(string[] args)
    {
        var hook = args[0] == "codex-hook"; var quiet = hook || args.Contains("--quiet");
        try
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 1; i < args.Length; i++)
            {
                if (args[i] == "--quiet") continue;
                if (!args[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= args.Length || !values.TryAdd(args[i], args[++i]))
                    throw new ArgumentException("Use --binding <file>, or codex-setup --workspace <directory> --connection <file> --state-directory <directory>.");
            }
            string Required(string name) => values.TryGetValue(name, out var value) ? value : throw new ArgumentException(name + " is required.");
            if (args[0] == "codex-setup")
            {
                var connection = JsonFile.Read<SyncConnection>(Required("--connection"));
                using var api = new CrewClient(connection.ApiUrl, () => CrewClient.ReadKeyFile(connection.KeyFile));
                var result = await Setup(api, Required("--workspace"), Required("--connection"), Required("--state-directory"),
                    Environment.ProcessPath!, values.GetValueOrDefault("--project-name"),
                    values.TryGetValue("--project-id", out var projectText) ? Guid.Parse(projectText) : null);
                if (!quiet) Console.WriteLine(JsonSerializer.Serialize(result, CrewJson.Options));
                return 0;
            }
            var bindingPath = Path.GetFullPath(Required("--binding"));
            var sync = new CodexTextSync(CodexSyncBinding.Load(bindingPath));
            if (hook)
            {
                var text = new StringBuilder(); var buffer = new char[8192]; int read;
                while ((read = await Console.In.ReadAsync(buffer)) > 0)
                {
                    text.Append(buffer, 0, read);
                    if (text.Length > 2_000_000) throw new ArgumentException("The Codex hook payload exceeds 2 MB.");
                }
                var input = JsonSerializer.Deserialize<CodexPromptEvent>(text.ToString(), CrewJson.Options)
                    ?? throw new ArgumentException("The Codex event is empty.");
                if ((await sync.Capture(input)).Ignored) return 0;
            }
            else if (args[0] == "codex-status")
            {
                var status = Path.Combine(CodexSyncBinding.Load(bindingPath).QueueDirectory, "status.json");
                Console.WriteLine(JsonSerializer.Serialize(new { pending = sync.PendingCount, lastTransfer = File.Exists(status) ? JsonFile.Read<JsonElement>(status) : (JsonElement?)null }, CrewJson.Options));
                return 0;
            }
            else if (args[0] != "codex-flush") throw new ArgumentException("Unknown Codex sync command.");
            var report = await sync.Flush();
            if (!quiet) Console.WriteLine(JsonSerializer.Serialize(report, CrewJson.Options));
            if (hook && report.Error != null) Console.Error.WriteLine("PromptCrew text sync: queued locally; " + report.Error);
            return hook || report.Error == null ? 0 : 1;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // Hook output must not be inserted into the model context or block the user's Codex prompt.
            var message = ConnectionFeedback.Describe(e);
            if (hook) Console.Error.WriteLine("PromptCrew text sync: " + message);
            else if (!quiet) Console.WriteLine(JsonSerializer.Serialize(new { error = message }, CrewJson.Options));
            return hook ? 0 : 1;
        }
    }

    public static async Task<object> Setup(CrewClient api, string workspace, string connectionFile, string stateDirectory,
        string toolsExecutable, string? projectName = null, Guid? projectId = null, CancellationToken ct = default)
    {
        workspace = CodexTextSync.CanonicalPath(workspace); stateDirectory = Path.GetFullPath(stateDirectory);
        if (!Directory.Exists(workspace)) throw new ArgumentException("The Codex workspace does not exist.");
        var session = await api.Session(ct);
        if (!session.SupportsCodexTextSync) throw new InvalidOperationException("Start the updated PromptCrew app before installing text sync.");
        if (!session.IsAdmin) throw new InvalidOperationException("Use the launcher's local administrator connection to install a project-scoped sync key.");
        Directory.CreateDirectory(stateDirectory);
        var bindingPath = Path.Combine(stateDirectory, "binding.json");
        CodexSyncBinding binding;
        if (File.Exists(bindingPath))
        {
            binding = CodexSyncBinding.Load(bindingPath);
            if (CodexTextSync.CanonicalPath(binding.WorkspaceRoot) != workspace || projectId.HasValue && projectId != binding.ProjectId)
                throw new InvalidOperationException("The existing binding targets another workspace or project. Use a separate state directory.");
            _ = await api.Employees(binding.ProjectId, ct);
        }
        else
        {
            var project = projectId.HasValue ? await api.Send<ProjectDto>(HttpMethod.Get, $"api/projects/{projectId}", ct: ct)
                : await api.SaveProject(null, new()
                {
                    Name = projectName ?? "Codex · " + Path.GetFileName(workspace),
                    Goal = "Keep user-submitted Codex text for this workspace.", Background = "Codex workspace: " + workspace,
                    Constraints = "Text input archive only. The archive employee does not configure Codex."
                }, ct);
            var employee = await api.SaveEmployee(project.Id, null, new()
            {
                Name = "Codex", Role = "Codex input archive",
                Responsibilities = "Archive user-submitted text. This profile is an archive destination, not a role prompt used by Codex.",
                BasePrompt = "Archive metadata only. This profile supplies no instructions to Codex."
            }, ct);
            var key = await api.IssueKey(new() { Name = "Codex text sync", ProjectIds = [project.Id] }, ct);
            var keyFile = Path.Combine(stateDirectory, "project.key");
            File.WriteAllText(keyFile, key.Token, new UTF8Encoding(false));
            binding = new()
            {
                WorkspaceRoot = workspace, ProjectId = project.Id, EmployeeId = employee.Id,
                ApiUrl = apiUrl(), ConnectionFile = Path.GetFullPath(connectionFile), KeyFile = keyFile,
                QueueDirectory = Path.Combine(stateDirectory, "queue")
            };
            JsonFile.Write(bindingPath, binding);
        }
        var script = Path.Combine(stateDirectory, "Capture-CodexPrompt.ps1");
        File.WriteAllText(script, HookScript(toolsExecutable), new UTF8Encoding(true));
        var hooksFile = Path.Combine(workspace, ".codex", "hooks.json");
        var backup = Path.Combine(stateDirectory, "hooks.before-install.json");
        if (File.Exists(hooksFile) && !File.Exists(backup)) File.Copy(hooksFile, backup);
        InstallHook(hooksFile, script, bindingPath);
        return new { bindingFile = bindingPath, hooksFile, binding.ProjectId, binding.EmployeeId, requiresHookTrust = true };

        string apiUrl() => JsonFile.Read<SyncConnection>(connectionFile).ApiUrl;
    }
    public static void InstallHook(string hooksFile, string script, string binding)
    {
        var document = File.Exists(hooksFile) ? JsonNode.Parse(File.ReadAllText(hooksFile))?.AsObject()
            ?? throw new InvalidDataException("The existing hooks file is empty.") : new JsonObject();
        if (document["hooks"] != null && document["hooks"] is not JsonObject) throw new InvalidDataException("The existing hooks property must be an object; no changes were made.");
        var hooks = document["hooks"] as JsonObject;
        if (hooks == null) { hooks = new(); document["hooks"] = hooks; }
        if (hooks["UserPromptSubmit"] != null && hooks["UserPromptSubmit"] is not JsonArray) throw new InvalidDataException("The existing UserPromptSubmit hooks must be an array; no changes were made.");
        var groups = hooks["UserPromptSubmit"] as JsonArray;
        if (groups == null) { groups = new(); hooks["UserPromptSubmit"] = groups; }
        foreach (var group in groups.OfType<JsonObject>().ToArray())
        {
            if (group["hooks"] is not JsonArray handlers) continue;
            foreach (var handler in handlers.OfType<JsonObject>().Where(h => h["statusMessage"]?.GetValue<string>() == "Sync prompt to PromptCrew").ToArray()) handlers.Remove(handler);
            if (handlers.Count == 0) groups.Remove(group);
        }
        // Parameters are quoted data, never event text. Only the Windows project installer uses this command.
        if (script.Contains('"') || binding.Contains('"')) throw new ArgumentException("Hook paths cannot contain a quote.");
        var command = $"powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"{script}\" -Binding \"{binding}\"";
        groups.Add(new JsonObject { ["hooks"] = new JsonArray(new JsonObject
        {
            ["type"] = "command", ["command"] = command, ["command_windows"] = command,
            ["async"] = true, ["timeout"] = 120, ["statusMessage"] = "Sync prompt to PromptCrew"
        }) });
        JsonFile.Write(hooksFile, document);
    }
    private static string HookScript(string tool) => """
param([Parameter(Mandatory)][string]$Binding)
$ErrorActionPreference = 'Stop'
try {
    [Console]::InputEncoding = New-Object System.Text.UTF8Encoding($false)
    $payload = [Console]::In.ReadToEnd()
    $start = New-Object System.Diagnostics.ProcessStartInfo
    $start.FileName = '__TOOLS__'
    $start.Arguments = 'codex-hook --binding "' + $Binding + '"'
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.WindowStyle = [System.Diagnostics.ProcessWindowStyle]::Hidden
    $start.RedirectStandardInput = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $process = [System.Diagnostics.Process]::Start($start)
    $process.StandardInput.Write($payload)
    $process.StandardInput.Close()
    $null = $process.StandardOutput.ReadToEnd()
    $diagnostic = $process.StandardError.ReadToEnd()
    $process.WaitForExit()
    if ($diagnostic) { [Console]::Error.Write($diagnostic) }
    $process.Dispose()
} catch { [Console]::Error.WriteLine('PromptCrew text sync could not capture this input: ' + $_.Exception.Message) }
exit 0
""".Replace("__TOOLS__", tool.Replace("'", "''"));
}
