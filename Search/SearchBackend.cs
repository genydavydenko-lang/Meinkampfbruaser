using System.Diagnostics;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;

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
    private Process? _indexerProcess;
    private string? _apiExecutablePath;
    private bool _indexerStarted;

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
        if (await ProbeAsync())
        {
            StartIndexerIfNeeded();
            return SearchBackendStatus.Ready;
        }

        await _gate.WaitAsync();
        try
        {
            // Another search or another browser window may have started it while we waited.
            if (await ProbeAsync())
            {
                StartIndexerIfNeeded();
                return SearchBackendStatus.Ready;
            }

            if (_process is { } existing && !HasExited(existing))
            {
                if (!await WaitForReadyAsync(existing)) return SearchBackendStatus.StartFailed;
                StartIndexerIfNeeded();
                return SearchBackendStatus.Ready;
            }

            var executable = FindExecutable();
            if (executable is null)
            {
                Log($"{ExecutableName} not found in the search folder next to the browser");
                return SearchBackendStatus.NotInstalled;
            }

            if (await IsPortListeningAsync())
            {
                Log($"port {Port} is used by another program that does not answer /api/stats");
                return SearchBackendStatus.PortBusy;
            }

            _apiExecutablePath = executable;
            if (!TryStart(executable)) return SearchBackendStatus.StartFailed;
            if (!await WaitForReadyAsync(_process!)) return SearchBackendStatus.StartFailed;
            StartIndexerIfNeeded();
            return SearchBackendStatus.Ready;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Stops the backend only when this browser process started it.</summary>
    public void Shutdown()
    {
        StopProcess(ref _indexerProcess);
        StopProcess(ref _process);
    }

    private static void StopProcess(ref Process? process)
    {
        var current = process;
        process = null;
        if (current is null) return;
        try
        {
            if (!HasExited(current)) current.Kill(entireProcessTree: true);
            current.WaitForExit(3000);
        }
        catch
        {
            // A child process that has already exited is not an error.
        }
        finally
        {
            current.Dispose();
        }
    }

    private void StartIndexerIfNeeded()
    {
        if (_indexerStarted) return;

        var api = _apiExecutablePath ?? FindExecutable();
        var folder = api is null ? null : Path.GetDirectoryName(api);
        var executable = folder is null ? null : Path.Combine(folder, "browsersearch.exe");
        if (executable is null || !File.Exists(executable))
        {
            Log("browsersearch.exe not found next to the API; automatic indexing is unavailable");
            return;
        }

        try
        {
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = folder!,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            start.ArgumentList.Add("index");
            start.Environment["DOTNET_NOLOGO"] = "1";
            start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";

            var process = new Process { StartInfo = start, EnableRaisingEvents = true };
            process.OutputDataReceived += (_, e) => Log("indexer: " + e.Data);
            process.ErrorDataReceived += (_, e) => Log("indexer error: " + e.Data);
            if (!process.Start())
            {
                Log("indexer process did not start");
                process.Dispose();
                return;
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            _indexerProcess = process;
            _indexerStarted = true;
            Log("automatic indexing started");
        }
        catch (Exception ex)
        {
            Log("cannot start indexer: " + ex.Message);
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

            if (!process.Start())
            {
                Log("backend process did not start");
                return false;
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            _process = process;
            Log($"started {executable}");
            return true;
        }
        catch (Exception ex)
        {
            Log("cannot start backend: " + ex.Message);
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
                Log($"backend exited with code {SafeExitCode(process)}");
                return false;
            }

            if (await ProbeAsync()) return true;
            await Task.Delay(250);
        }

        Log($"backend did not answer {BaseUrl}/api/stats in time");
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
    }
}
