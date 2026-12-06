using System.Diagnostics;
using System.Globalization;
using System.Security;

namespace Plus49DEHilfe;

internal static class AppLogger
{
    private static readonly object SyncRoot = new();
    private static readonly string LogDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Plus49DEHilfe");

    public static string LogFilePath => Path.Combine(LogDirectory, "app.log");

    public static void Initialize()
    {
        Directory.CreateDirectory(LogDirectory);
    }

    public static void TryLogException(string context, Exception exception)
    {
        try
        {
            Write($"[{DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture)}] {context}{Environment.NewLine}{exception}");
        }
        catch (Exception loggingException) when (
            loggingException is IOException
                or UnauthorizedAccessException
                or SecurityException
                or ArgumentException
                or NotSupportedException)
        {
            Trace.TraceError("Could not write the application log: {0}", loggingException);
        }
    }

    public static void TryLogMessage(string message)
    {
        try
        {
            Write($"[{DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture)}] {message}");
        }
        catch (Exception loggingException) when (
            loggingException is IOException
                or UnauthorizedAccessException
                or SecurityException
                or ArgumentException
                or NotSupportedException)
        {
            Trace.TraceError("Could not write the application log: {0}", loggingException);
        }
    }

    private static void Write(string entry)
    {
        lock (SyncRoot)
        {
            Directory.CreateDirectory(LogDirectory);
            File.AppendAllText(LogFilePath, entry + Environment.NewLine);
        }
    }
}
