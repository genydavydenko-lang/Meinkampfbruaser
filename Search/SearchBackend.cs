using System.Diagnostics;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using Browser.Diagnostics;

namespace Browser.Search;

internal enum SearchBackendStatus
{
    Ready,
    NotInstalled,
    PortBusy,
    StartFailed
}

/// <summary>
/// Owns the local search backend process. The API listens only on 127.0.0.1:5180.
/// The browser starts it on the first search request, never at startup, and stops it on exit.
/// </summary>
internal sealed class SearchBackend
{
    public const int Port = 5180;
    private const string ExecutableName = "browsersearch-api.exe";
    private static readonly TimeSpan ReadyTimeout = TimeSpan.FromSeconds(20);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(3) };
    private readonly StringBuilder _log = new();
    private Process? _process;

    public static SearchBackend Instance { get; } = new();

    public static string BaseUrl => $"http://127.0.0.1:{Port}";

    public static Uri SearchUri(string query) => new($"{BaseUrl}/search?q={Uri.EscapeDataString(query)}");

    /// <summary>Recent output of the backend process. Shown on the internal error page only.</summary>
    public string LastLog
    {
        get { lock (_log) return _log.ToString().Trim(); }
    }

    public async Task<SearchBackendStatus> EnsureReadyAsync()
    {
        if (await ProbeAsync()) return SearchBackendStatus.Ready;

        await _gate.WaitAsync();
        try
        {
            // Another search or another browser window may have started it while we waited.
            if (await ProbeAsync()) return SearchBackendStatus.Ready;

            if (_process is { } existing && !HasExited(existing))
                return await WaitForReadyAsync(existing) ? SearchBackendStatus.Ready : SearchBackendStatus.StartFailed;

            var executable = FindExecutable();
            if (executable is null)
            {
                Log($"{ExecutableName} not found in the search folder next to the browser");
                CrashLogger.Error("SearchBackend", "Backend executable was not found.");
                return SearchBackendStatus.NotInstalled;
            }

            if (await IsPortListeningAsync())
            {
                Log($"port {Port} is used by another program that does not answer /api/stats");
                CrashLogger.Error("SearchBackend", $"Port {Port} is occupied by a process that does not answer the health probe.");
                return SearchBackendStatus.PortBusy;
            }

            if (!TryStart(executable)) return SearchBackendStatus.StartFailed;
            return await WaitForReadyAsync(_process!) ? SearchBackendStatus.Ready : SearchBackendStatus.StartFailed;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Stops the backend only when this browser process started it.</summary>
    public void Shutdown()
    {
        var process = _process;
        _process = null;
        if (process is null) return;
        CrashLogger.Info("SearchBackend", "Stopping backend process started by this browser.");
        try
        {
            if (!HasExited(process)) process.Kill(entireProcessTree: true);
            process.WaitForExit(3000);
            CrashLogger.Info("SearchBackend", "Backend shutdown requested and process wait completed.");
        }
        catch (Exception ex)
        {
            CrashLogger.Exception("SearchBackend", ex, "Error while stopping the backend process.");
        }
        finally
        {
            process.Dispose();
        }
    }

    private async Task<bool> ProbeAsync()
    {
        try
        {
            using var response = await _http.GetAsync(BaseUrl + "/api/stats", HttpCompletionOption.ResponseHeadersRead);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<bool> IsPortListeningAsync()
    {
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync("127.0.0.1", Port).WaitAsync(TimeSpan.FromMilliseconds(700));
            return client.Connected;
        }
        catch
        {
            return false;
        }
    }

    private bool TryStart(string executable)
    {
        try
        {
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(executable)!,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            start.Environment["BROWSERSEARCH_URL"] = BaseUrl;
            start.Environment["DOTNET_NOLOGO"] = "1";
            start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";

            var process = new Process { StartInfo = start, EnableRaisingEvents = true };
            process.OutputDataReceived += (_, e) => Log(e.Data);
            process.ErrorDataReceived += (_, e) => Log(e.Data);
            process.Exited += (_, _) =>
            {
                try { CrashLogger.Warning("SearchBackend", $"Backend process exited. Exit code: {process.ExitCode}."); }
                catch (Exception ex) { CrashLogger.Exception("SearchBackend", ex, "Could not read backend exit code."); }
            };

            if (!process.Start())
            {
                Log("backend process did not start");
                return false;
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            _process = process;
            Log($"started {executable}");
            CrashLogger.Info("SearchBackend", $"Started backend process. PID={process.Id}; executable={Path.GetFileName(executable)}.");
            return true;
        }
        catch (Exception ex)
        {
            Log("cannot start backend: " + ex.Message);
            CrashLogger.Exception("SearchBackend", ex, "Failed to start backend executable.");
            return false;
        }
    }

    private async Task<bool> WaitForReadyAsync(Process process)
    {
        var deadline = DateTime.UtcNow + ReadyTimeout;
        while (DateTime.UtcNow < deadline)
        {
            if (HasExited(process))
            {
                var exitCode = SafeExitCode(process);
                Log($"backend exited with code {exitCode}");
                CrashLogger.Error("SearchBackend", $"Backend exited before becoming ready. Exit code: {exitCode}.");
                return false;
            }

            if (await ProbeAsync())
            {
                CrashLogger.Info("SearchBackend", "Backend health probe succeeded.");
                return true;
            }
            await Task.Delay(250);
        }

        Log($"backend did not answer {BaseUrl}/api/stats in time");
        CrashLogger.Error("SearchBackend", $"Backend readiness timed out after {ReadyTimeout.TotalSeconds:0} seconds.");
        return false;
    }

    private static bool HasExited(Process process)
    {
        try
        {
            return process.HasExited;
        }
        catch
        {
            return true;
        }
    }

    private static int SafeExitCode(Process process)
    {
        try
        {
            return process.ExitCode;
        }
        catch
        {
            return -1;
        }
    }

    private static string? FindExecutable()
    {
        var configured = Environment.GetEnvironmentVariable("BROWSERSEARCH_API_PATH");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
            return Path.GetFullPath(configured);

        var packaged = Path.Combine(AppContext.BaseDirectory, "search", ExecutableName);
        if (File.Exists(packaged)) return packaged;

        var beside = Path.Combine(AppContext.BaseDirectory, ExecutableName);
        if (File.Exists(beside)) return beside;

        // Development layout: bin/Debug/net10.0-windows under the repository root.
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (var depth = 0; depth < 8 && directory is not null; depth++, directory = directory.Parent)
        {
            foreach (var configuration in new[] { "Release", "Debug" })
            {
                var candidate = Path.Combine(directory.FullName, "SearchEngine", "src", "BrowserSearch.Api",
                    "bin", configuration, "net10.0", ExecutableName);
                if (File.Exists(candidate)) return candidate;
            }
        }

        return null;
    }

    private void Log(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        lock (_log)
        {
            _log.AppendLine(line.Trim());
            if (_log.Length > 4000) _log.Remove(0, _log.Length - 4000);
        }
        CrashLogger.BackendOutput(line);
    }
}
