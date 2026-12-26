using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PromptCrew.Launcher;

internal static class Program
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(nint owner, string text, string caption, uint type);

    [STAThread]
    private static int Main(string[] args)
    {
        Options? options = null;
        try
        {
            options = Options.Parse(args);
            var identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(options.DataDirectory.ToUpperInvariant())));
            using var instance = new Mutex(false, @"Local\PromptCrew-" + identity);
            var acquired = false;
            try
            {
                try { acquired = instance.WaitOne(0); }
                catch (AbandonedMutexException) { acquired = true; }
                if (!acquired) throw new InvalidOperationException("This workspace is already open. Use the PromptCrew window in the taskbar.");
                Run(options).GetAwaiter().GetResult();
                return 0;
            }
            finally { if (acquired) instance.ReleaseMutex(); }
        }
        catch (Exception e)
        {
            var message = "Could not start PromptCrew:\n\n" + e.Message;
            if (options?.CaptureDirectory is { } capture)
            {
                Directory.CreateDirectory(capture);
                File.WriteAllText(Path.Combine(capture, "launch-error.txt"), message);
            }
            else MessageBoxW(0, message, "PromptCrew could not start", 0x10);
            return 1;
        }
    }

    private static async Task Run(Options options)
    {
        var apiPath = Path.Combine(options.PackageDirectory, "api", "PromptCrew.Api.exe");
        var desktopPath = Path.Combine(options.PackageDirectory, "desktop", "PromptCrew.Desktop.exe");
        if (!File.Exists(apiPath) || !File.Exists(desktopPath))
            throw new FileNotFoundException("Extract the entire package and keep the api and desktop folders beside the executable.");
        Directory.CreateDirectory(options.DataDirectory);
        var port = ChoosePort(options.Port);
        var address = "http://127.0.0.1:" + port;
        var keyPath = Path.Combine(options.DataDirectory, "admin.key");
        var environment = new Dictionary<string, string>
        {
            ["PromptCrew__DataDirectory"] = options.DataDirectory,
            ["PromptCrew__DemoMode"] = options.Demo.ToString(),
            ["PromptCrew__AdminKeyFile"] = keyPath,
            ["ASPNETCORE_URLS"] = address,
            ["ASPNETCORE_ENVIRONMENT"] = "Development",
            ["PROMPTCREW_API_URL"] = address,
            ["PROMPTCREW_KEY_FILE"] = keyPath,
            ["PROMPTCREW_SETTINGS_FILE"] = Path.Combine(options.DataDirectory, "desktop-settings.json")
        };
        var apiStart = StartInfo(apiPath, options.PackageDirectory, environment);
        apiStart.RedirectStandardOutput = apiStart.RedirectStandardError = true;
        apiStart.WindowStyle = ProcessWindowStyle.Hidden;
        var suffix = Environment.ProcessId.ToString();
        var logPath = Path.Combine(options.DataDirectory, "api-" + suffix + ".log");
        var errorPath = Path.Combine(options.DataDirectory, "api-error-" + suffix + ".log");
        await using var log = File.Create(logPath);
        await using var error = File.Create(errorPath);
        using var api = Process.Start(apiStart) ?? throw new InvalidOperationException("Could not start the local service.");
        var readOutput = api.StandardOutput.BaseStream.CopyToAsync(log);
        var readError = api.StandardError.BaseStream.CopyToAsync(error);
        try
        {
            await Ready(api, address, keyPath, errorPath);
            File.WriteAllText(Path.Combine(options.DataDirectory, "connection.json"),
                JsonSerializer.Serialize(new { apiUrl = address, keyFile = keyPath }));
            FlushCodexQueues(options);
            var desktopStart = StartInfo(desktopPath, options.PackageDirectory, environment);
            string? image = null;
            if (options.CaptureDirectory is { } capture)
            {
                Directory.CreateDirectory(capture);
                image = Path.Combine(capture, "desktop.png");
                desktopStart.ArgumentList.Add("--capture"); desktopStart.ArgumentList.Add(image);
            }
            using var desktop = Process.Start(desktopStart) ?? throw new InvalidOperationException("Could not open the desktop application.");
            await desktop.WaitForExitAsync();
            if (desktop.ExitCode != 0) throw new InvalidOperationException("The desktop closed unexpectedly. Service log: " + errorPath);
            if (image != null && !File.Exists(image)) throw new InvalidOperationException("The desktop did not produce the expected verification screenshot.");
        }
        finally
        {
            if (!api.HasExited)
            {
                try { api.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) { }
            }
            await api.WaitForExitAsync();
            await Task.WhenAll(readOutput, readError);
        }
        if (options.CaptureDirectory is { } resultDirectory)
            File.WriteAllText(Path.Combine(resultDirectory, "launch-check.json"), JsonSerializer.Serialize(new
            { ok = true, authenticated = true, apiStopped = api.HasExited, demo = options.Demo, port }));
    }

    private static ProcessStartInfo StartInfo(string file, string directory, Dictionary<string, string> environment)
    {
        var start = new ProcessStartInfo(file) { WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true };
        foreach (var pair in environment) start.Environment[pair.Key] = pair.Value;
        start.Environment.Remove("PromptCrew__AdminKey");
        return start;
    }

    private static void FlushCodexQueues(Options options)
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PromptCrew", "codex-sync");
        var tool = Path.Combine(options.PackageDirectory, "tools", "PromptCrew.Tools.exe");
        if (!Directory.Exists(root) || !File.Exists(tool)) return;
        string[] directories;
        try { directories = Directory.GetDirectories(root); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return; }
        foreach (var directory in directories)
        {
            try
            {
                var binding = Path.Combine(directory, "binding.json");
                if (!File.Exists(binding)) continue;
                using var document = JsonDocument.Parse(File.ReadAllText(binding));
                var config = document.RootElement;
                if (!config.TryGetProperty("connectionFile", out var file) ||
                    !string.Equals(Path.GetFullPath(file.GetString()!), Path.Combine(options.DataDirectory, "connection.json"), StringComparison.OrdinalIgnoreCase)) continue;
                var start = new ProcessStartInfo(tool) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = options.PackageDirectory };
                foreach (var value in new[] { "codex-flush", "--binding", binding, "--quiet" }) start.ArgumentList.Add(value);
                Process.Start(start)?.Dispose();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { /* An invalid optional binding must not prevent opening the app. */ }
        }
    }

    private static int ChoosePort(int? requested)
    {
        var first = requested ?? 5283;
        var last = requested ?? 5382;
        for (var port = first; port <= last; port++)
        {
            var listener = new TcpListener(IPAddress.Loopback, port);
            try { listener.Start(); return port; }
            catch (SocketException) { }
            finally { listener.Stop(); }
        }
        throw new InvalidOperationException("No local port is available. Close an old instance or use --port to choose another port.");
    }

    private static async Task Ready(Process api, string address, string keyPath, string errorPath)
    {
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
        { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(1) };
        var deadline = Stopwatch.StartNew();
        while (deadline.Elapsed < TimeSpan.FromSeconds(25))
        {
            if (api.HasExited) throw new InvalidOperationException("The local service could not start. Log: " + errorPath);
            try
            {
                using var response = await http.GetAsync("/health");
                using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
                if (response.IsSuccessStatusCode && body.RootElement.GetProperty("product").GetString() == "PromptCrew" && File.Exists(keyPath))
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, "/api/session");
                    request.Headers.Add("X-Api-Key", File.ReadAllText(keyPath).Trim());
                    using var session = await http.SendAsync(request);
                    if (session.IsSuccessStatusCode) return;
                }
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or IOException) { }
            await Task.Delay(150);
        }
        throw new InvalidOperationException("The service took too long to start. Log: " + errorPath);
    }
}

internal sealed record Options(bool Demo, string PackageDirectory, string DataDirectory, string? CaptureDirectory, int? Port)
{
    public static Options Parse(string[] args)
    {
        var demo = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "").EndsWith("-Demo", StringComparison.OrdinalIgnoreCase);
        var package = AppContext.BaseDirectory;
        string? data = null, capture = null; int? port = null;
        for (var i = 0; i < args.Length; i++)
        {
            string Value() => ++i < args.Length ? args[i] : throw new ArgumentException("Missing argument value: " + args[i - 1]);
            switch (args[i])
            {
                case "--demo": demo = true; break;
                case "--package-directory": package = Value(); break;
                case "--data-directory": data = Value(); break;
                case "--capture-directory": capture = Value(); break;
                case "--port":
                    if (!int.TryParse(Value(), out var parsed) || parsed is < 1024 or > 65535) throw new ArgumentException("Port must be between 1024 and 65535.");
                    port = parsed; break;
                default: throw new ArgumentException("Unknown argument:" + args[i]);
            }
        }
        data ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PromptCrew", demo ? "demo-en" : "personal");
        return new(demo, Path.GetFullPath(package), Path.GetFullPath(data), capture == null ? null : Path.GetFullPath(capture), port);
    }
}
