using Browser.Diagnostics;

namespace Browser;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        CrashLogger.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        ApplicationConfiguration.Initialize();

        CrashLogger.Info("Startup", "Browser process starting.");
        try
        {
            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            CrashLogger.Exception("Fatal", ex, "Exception escaped Application.Run.");
            throw;
        }
        finally
        {
            CrashLogger.Info("Shutdown", "Application.Run returned.");
            CrashLogger.Flush();
        }
    }
}
