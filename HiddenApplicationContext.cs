using System.Runtime.InteropServices;
using System.Threading;

namespace Plus49DEHilfe;

internal sealed class HiddenApplicationContext : ApplicationContext
{
    private readonly TrayMessageControl _uiDispatcher = new();
    private readonly ContextMenuStrip _contextMenu = new();
    private readonly EventWaitHandle _activationEvent;
    private readonly Icon _applicationIcon;
    private readonly NotifyIcon _trayIcon;
    private KeyboardHook? _keyboardHook;
    private RegisteredWaitHandle? _activationWait;
    private GermanCharactersForm? _charactersForm;
    private volatile bool _isExiting;
    private bool _isDisposed;

    public HiddenApplicationContext(EventWaitHandle activationEvent, Icon applicationIcon)
    {
        _activationEvent = activationEvent;
        _applicationIcon = applicationIcon;
        _uiDispatcher.ExplorerRestarted += OnExplorerRestarted;
        _ = _uiDispatcher.Handle;

        _contextMenu.Items.Add("Show German Characters", null, (_, _) => ShowGermanCharacters());
        _contextMenu.Items.Add("Exit", null, (_, _) => ExitThread());

        _trayIcon = new NotifyIcon
        {
            Icon = _applicationIcon,
            Text = "Plus49DEHilfe",
            ContextMenuStrip = _contextMenu,
            Visible = true
        };

        try
        {
            _keyboardHook = new KeyboardHook();
            _keyboardHook.SequenceDetected += OnSequenceDetected;
            _activationWait = ThreadPool.RegisterWaitForSingleObject(
                _activationEvent,
                OnActivationEvent,
                null,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }
        catch (Exception exception)
        {
            Cleanup();
            throw new InvalidOperationException("The application could not start its keyboard hook or activation listener.", exception);
        }
    }

    private void OnSequenceDetected(object? sender, EventArgs e)
    {
        if (_isExiting || _uiDispatcher.IsDisposed)
        {
            return;
        }

        DispatchShow();
    }

    private void OnActivationEvent(object? state, bool timedOut)
    {
        if (timedOut || _isExiting || _uiDispatcher.IsDisposed)
        {
            return;
        }

        DispatchShow();
    }

    private void DispatchShow()
    {
        try
        {
            if (_uiDispatcher.InvokeRequired)
            {
                _uiDispatcher.BeginInvoke((Action)ShowGermanCharacters);
            }
            else
            {
                ShowGermanCharacters();
            }
        }
        catch (InvalidOperationException exception) when (_isExiting || _uiDispatcher.IsDisposed)
        {
            AppLogger.TryLogException("Window activation ended during shutdown", exception);
        }
    }

    private void ShowGermanCharacters()
    {
        if (_isExiting)
        {
            return;
        }

        if (_charactersForm is { IsDisposed: false } existingForm)
        {
            if (existingForm.WindowState == FormWindowState.Minimized)
            {
                existingForm.WindowState = FormWindowState.Normal;
            }

            existingForm.Show();
            existingForm.BringToFront();
            existingForm.Activate();
            return;
        }

        var form = new GermanCharactersForm(_applicationIcon);
        form.FormClosed += OnCharactersFormClosed;
        _charactersForm = form;
        form.Show();
        form.Activate();
    }

    private void OnCharactersFormClosed(object? sender, FormClosedEventArgs e)
    {
        if (ReferenceEquals(sender, _charactersForm))
        {
            _charactersForm = null;
        }
    }

    protected override void ExitThreadCore()
    {
        Cleanup();
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Cleanup();
        }

        base.Dispose(disposing);
    }

    public void ShutdownAfterError()
    {
        RemoveKeyboardHook();
        RequestExit();
    }

    public void ShutdownForSessionEnding()
    {
        RemoveKeyboardHook();
        RequestExit();
    }

    public void RemoveKeyboardHook()
    {
        var hook = Interlocked.Exchange(ref _keyboardHook, null);
        if (hook is null)
        {
            return;
        }

        hook.SequenceDetected -= OnSequenceDetected;
        try
        {
            hook.Dispose();
        }
        catch (Exception exception)
        {
            AppLogger.TryLogException("Removing the keyboard hook", exception);
        }
    }

    private void RequestExit()
    {
        if (_isExiting || _uiDispatcher.IsDisposed)
        {
            return;
        }

        DispatchExit();
    }

    private void DispatchExit()
    {
        try
        {
            if (_uiDispatcher.InvokeRequired)
            {
                _uiDispatcher.BeginInvoke((Action)ExitThread);
            }
            else
            {
                ExitThread();
            }
        }
        catch (InvalidOperationException exception) when (_isExiting || _uiDispatcher.IsDisposed)
        {
            AppLogger.TryLogException("Application exit dispatch ended during shutdown", exception);
        }
    }

    private void OnExplorerRestarted(object? sender, EventArgs e)
    {
        if (!_isExiting)
        {
            _trayIcon.Visible = false;
            _trayIcon.Visible = true;
        }
    }

    private void Cleanup()
    {
        if (_isDisposed)
        {
            return;
        }

        _isExiting = true;
        _isDisposed = true;

        _activationWait?.Unregister(null);
        _activationWait = null;
        RemoveKeyboardHook();

        if (_charactersForm is { IsDisposed: false } form)
        {
            form.Close();
        }

        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _contextMenu.Dispose();
        _uiDispatcher.ExplorerRestarted -= OnExplorerRestarted;
        _uiDispatcher.Dispose();
    }

    private sealed class TrayMessageControl : Control
    {
        private readonly int _taskbarCreatedMessage;

        public event EventHandler? ExplorerRestarted;

        public TrayMessageControl()
        {
            _taskbarCreatedMessage = unchecked((int)RegisterWindowMessage("TaskbarCreated"));
            if (_taskbarCreatedMessage == 0)
            {
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
        }

        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (message.Msg == _taskbarCreatedMessage)
            {
                ExplorerRestarted?.Invoke(this, EventArgs.Empty);
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint RegisterWindowMessage(string message);
    }
}
