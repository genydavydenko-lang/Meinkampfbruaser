using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Browser.Diagnostics;

/// <summary>
/// Process-wide diagnostics sink. It is intentionally independent from the browser UI
/// and writes synchronously so the last useful events survive most managed crashes.
/// </summary>
internal static class CrashLogger
{
    private static readonly object Gate = new();
    private static StreamWriter? _writer;
    private static bool _initialized;
    private static string _logDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Browser", "Logs");
    private static string _currentLogPath = string.Empty;

    public static string LogDirectory => _logDirectory;
    public static string CurrentLogPath => _currentLogPath;

    public static void Initialize()
    {
        lock (Gate)
        {
            if (_initialized) return;
            _initialized = true;

            var roots = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Browser", "Logs"),
                Path.Combine(Path.GetTempPath(), "Browser", "Logs")
            };

            foreach (var root in roots)
            {
                try
                {
                    Directory.CreateDirectory(root);
                    var file = $"browser-{DateTime.Now:yyyyMMdd-HHmmssfff}-{Environment.ProcessId}-{Guid.NewGuid():N}.log";
                    var path = Path.Combine(root, file);
                    var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                    _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                    _logDirectory = root;
                    _currentLogPath = path;
                    break;
                }
                catch
                {
                    // Try the fallback location. Logging must never prevent browser startup.
                }
            }

            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            Application.ThreadException += OnThreadException;
            TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;

            WriteLocked("INFO", "Diagnostics", "========== SESSION START ==========");
            WriteLocked("INFO", "Diagnostics", $"Log file: {_currentLogPath}");
            WriteLocked("INFO", "Diagnostics", $"Application: {Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "unknown"}");
            WriteLocked("INFO", "Diagnostics", $".NET: {Environment.Version}; OS: {Environment.OSVersion}; 64-bit OS: {Environment.Is64BitOperatingSystem}; 64-bit process: {Environment.Is64BitProcess}");
            WriteLocked("INFO", "Diagnostics", $"Process ID: {Environment.ProcessId}; Base directory: {AppContext.BaseDirectory}");
            WriteLocked("INFO", "Diagnostics", "Search queries and full page URLs are not intentionally recorded.");
            PruneOldLogs();
        }
    }

    public static void Info(string area, string message) => Write("INFO", area, message);
    public static void Warning(string area, string message) => Write("WARN", area, message);
    public static void Error(string area, string message) => Write("ERROR", area, message);

    public static void Exception(string area, Exception exception, string context)
    {
        if (exception is null) return;
        Write("EXCEPTION", area, context + Environment.NewLine + exception);
    }

    public static void BackendOutput(string? line)
    {
        if (string.IsNullOrWhiteSpace(line)) return;
        var safe = Redact(line.Trim());
        if (safe.Length > 3000) safe = safe[..3000] + "… [truncated]";
        Write("BACKEND", "SearchBackend", safe);
    }

    public static string SafeUrl(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "(empty)";
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)) return "(non-absolute URL)";
        if (uri.IsFile) return "file://(local file)";
        var builder = new UriBuilder(uri) { UserName = string.Empty, Password = string.Empty, Path = string.Empty, Query = string.Empty, Fragment = string.Empty };
        return builder.Uri.GetLeftPart(UriPartial.Authority);
    }

    public static void OpenLogDirectory()
    {
        try
        {
            Directory.CreateDirectory(_logDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = _logDirectory,
                UseShellExecute = true
            });
            Info("Diagnostics", "Opened log directory.");
        }
        catch (Exception ex)
        {
            Exception("Diagnostics", ex, "Could not open log directory.");
        }
    }

    public static void Flush()
    {
        lock (Gate)
        {
            try { _writer?.Flush(); }
            catch { }
        }
    }

    private static void Write(string level, string area, string message)
    {
        lock (Gate)
        {
            if (!_initialized) return;
            WriteLocked(level, area, Redact(message));
        }
    }

    private static void WriteLocked(string level, string area, string message)
    {
        try
        {
            var timestamp = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz");
            var normalized = (message ?? string.Empty).Replace("\r\n", "\n").Replace("\r", "\n");
            _writer?.WriteLine($"[{timestamp}] [{level}] [{area}] {normalized.Replace("\n", Environment.NewLine + "    ")}");
            _writer?.Flush();
        }
        catch
        {
            // Diagnostics must not become a second source of application failure.
        }
    }

    private static string Redact(string value)
    {
        var safe = Regex.Replace(value, @"(?i)(https?://[^\s?""'<>]+)\?[^\s""'<>]*", "$1?[query redacted]");
        safe = Regex.Replace(safe, @"(?i)(authorization|password|passwd|token|api[_-]?key)(\s*[:=]\s*)[^\s,;]+", "$1$2[redacted]");
        return safe;
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
            Exception("Fatal", ex, $"Unhandled exception. IsTerminating={e.IsTerminating}");
        else
            Error("Fatal", $"Unhandled non-Exception object. IsTerminating={e.IsTerminating}; Type={e.ExceptionObject?.GetType().FullName ?? "null"}");
        Flush();
    }

    private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
    {
        Exception("UI Thread", e.Exception, "Unhandled Windows Forms UI-thread exception.");
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Exception("Background Task", e.Exception, "Unobserved task exception.");
        e.SetObserved();
    }

    private static void OnProcessExit(object? sender, EventArgs e)
    {
        Info("Diagnostics", "========== SESSION END ==========");
        Flush();
    }

    private static void PruneOldLogs()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(_logDirectory, "browser-*.log"))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddDays(-30))
                        File.Delete(file);
                }
                catch { }
            }
        }
        catch { }
    }
}
