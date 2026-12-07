using System.Threading;
using Microsoft.Win32;

namespace Plus49DEHilfe;

static class Program
{
    private const string InstanceMutexName = @"Local\Plus49DEHilfe.Instance";
    private const string ActivationEventName = @"Local\Plus49DEHilfe.Activate";

    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        try
        {
            AppLogger.Initialize();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                $"Plus49DEHilfe could not initialize its local log file.{Environment.NewLine}{exception.Message}",
                "Plus49DEHilfe",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        Mutex? instanceMutex = null;
        EventWaitHandle? activationEvent = null;
        Icon? applicationIcon = null;
        HiddenApplicationContext? applicationContext = null;
        var ownsMutex = false;

        try
        {
            instanceMutex = new Mutex(true, InstanceMutexName, out var createdNew);
            ownsMutex = createdNew;

            if (!createdNew)
            {
                try
                {
                    ownsMutex = instanceMutex.WaitOne(0);
                }
                catch (AbandonedMutexException)
                {
                    ownsMutex = true;
                }
            }

            if (!ownsMutex)
            {
                SignalExistingInstance();
                return;
            }

            activationEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivationEventName);
            applicationIcon = new Icon(Path.Combine(AppContext.BaseDirectory, "Plus49DEHilfe_NumLock_On.ico"));

            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
            AppDomain.CurrentDomain.ProcessExit += OnProcessExit;
            SystemEvents.SessionEnding += OnSessionEnding;

            applicationContext = new HiddenApplicationContext(activationEvent, applicationIcon);
            _applicationContext = applicationContext;
            Application.Run(applicationContext);
        }
        catch (Exception exception)
        {
            AppLogger.TryLogException("Application startup or message loop", exception);
            MessageBox.Show(
                $"Plus49DEHilfe encountered an error. Details were written to:{Environment.NewLine}{AppLogger.LogFilePath}",
                "Plus49DEHilfe",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            SystemEvents.SessionEnding -= OnSessionEnding;
            AppDomain.CurrentDomain.ProcessExit -= OnProcessExit;
            AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
            Application.ThreadException -= OnThreadException;

            applicationContext?.Dispose();
            _applicationContext = null;
            applicationIcon?.Dispose();
            activationEvent?.Dispose();

            if (ownsMutex)
            {
                instanceMutex?.ReleaseMutex();
            }

            instanceMutex?.Dispose();
        }
    }

    private static void SignalExistingInstance()
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                using var activationEvent = EventWaitHandle.OpenExisting(ActivationEventName);
                activationEvent.Set();
                return;
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                Thread.Sleep(50);
            }
        }

        AppLogger.TryLogMessage("A second launch could not signal the running instance.");
        MessageBox.Show(
            "Plus49DEHilfe is already running, but its window could not be activated.",
            "Plus49DEHilfe",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
    {
        AppLogger.TryLogException("Windows Forms UI thread exception", e.Exception);
        _applicationContext?.ShutdownAfterError();
    }

    private static volatile HiddenApplicationContext? _applicationContext;

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception)
        {
            AppLogger.TryLogException("Unhandled application exception", exception);
        }
        else
        {
            AppLogger.TryLogMessage("An unhandled non-Exception error occurred.");
        }

        _applicationContext?.RemoveKeyboardHook();
    }

    private static void OnProcessExit(object? sender, EventArgs e) =>
        _applicationContext?.RemoveKeyboardHook();

    private static void OnSessionEnding(object sender, SessionEndingEventArgs e) =>
        _applicationContext?.ShutdownForSessionEnding();
}