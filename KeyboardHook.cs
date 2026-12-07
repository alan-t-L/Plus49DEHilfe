using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Plus49DEHilfe;

internal sealed class KeyboardHook : IDisposable
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;

    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkLeftControl = 0xA2;
    private const int VkRightControl = 0xA3;
    private const int VkLeftMenu = 0xA4;
    private const int VkRightMenu = 0xA5;
    private const int VkNumpad4 = 0x64;
    private const int VkNumpad9 = 0x69;
    private const int VkNumLock = 0x90;
    private const uint LlkhfInjected = 0x10;

    private readonly HookProcedure _hookProcedure;
    private readonly IntPtr _hookHandle;
    private bool _waitingForNumpad9;
    private bool _disposed;

    public event EventHandler? SequenceDetected;
    public event EventHandler? NumLockStateChanged;

    public KeyboardHook()
    {
        _hookProcedure = HookCallback;
        _hookHandle = SetWindowsHookEx(WhKeyboardLl, _hookProcedure, GetModuleHandle(null), 0);
        if (_hookHandle == IntPtr.Zero)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to install the global keyboard hook.");
        }
    }

    private IntPtr HookCallback(int code, IntPtr wParam, IntPtr lParam)
    {
        // Pass the event onward so this hook never consumes or suppresses keystrokes.
        var nextHookResult = CallNextHookEx(_hookHandle, code, wParam, lParam);

        if (code >= 0)
        {
            try
            {
                var hookData = Marshal.PtrToStructure<KeyboardLowLevelHookStruct>(lParam);
                var message = wParam.ToInt32();
                ProcessKeyboardMessage(message, hookData.VirtualKeyCode);

                if (unchecked((int)hookData.VirtualKeyCode) == VkNumLock
                    && message is WmKeyDown or WmSysKeyDown
                    && (hookData.Flags & LlkhfInjected) == 0)
                {
                    NumLockStateChanged?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (Exception exception)
            {
                AppLogger.TryLogException("Keyboard hook callback", exception);
            }
        }

        return nextHookResult;
    }

    private void ProcessKeyboardMessage(int message, uint virtualKeyCode)
    {
        var key = unchecked((int)virtualKeyCode);

        if (message is WmKeyUp or WmSysKeyUp)
        {
            if (IsControlOrAlt(key))
            {
                _waitingForNumpad9 = false;
            }

            return;
        }

        if (message is not (WmKeyDown or WmSysKeyDown))
        {
            return;
        }

        var modifiersHeld = IsModifierDown(VkLeftControl, VkRightControl, VkControl)
            && IsModifierDown(VkLeftMenu, VkRightMenu, VkMenu);

        if (!modifiersHeld)
        {
            _waitingForNumpad9 = false;
            return;
        }

        if (!_waitingForNumpad9)
        {
            _waitingForNumpad9 = key == VkNumpad4;
            return;
        }

        if (key == VkNumpad9)
        {
            _waitingForNumpad9 = false;
            SequenceDetected?.Invoke(this, EventArgs.Empty);
        }
        else if (!IsControlOrAlt(key))
        {
            _waitingForNumpad9 = key == VkNumpad4;
        }
    }

    private static bool IsControlOrAlt(int key) =>
        key is VkControl or VkMenu or VkLeftControl or VkRightControl or VkLeftMenu or VkRightMenu;

    private static bool IsModifierDown(int leftKey, int rightKey, int genericKey) =>
        IsKeyDown(leftKey) || IsKeyDown(rightKey) || IsKeyDown(genericKey);

    private static bool IsKeyDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;

    public static bool IsNumLockOn() => (GetKeyState(VkNumLock) & 1) != 0;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _waitingForNumpad9 = false;

        if (!UnhookWindowsHookEx(_hookHandle))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to remove the global keyboard hook.");
        }

        GC.SuppressFinalize(this);
    }

    private delegate IntPtr HookProcedure(int code, IntPtr wParam, IntPtr lParam);

    // Matches the native KBDLLHOOKSTRUCT layout supplied by Windows.
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardLowLevelHookStruct
    {
        public uint VirtualKeyCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public UIntPtr ExtraInfo;
    }

    // The low-level hook callback runs on the thread that installed the hook.
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int hookId, HookProcedure callback, IntPtr moduleHandle, uint threadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hookHandle);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hookHandle, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int virtualKey);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? moduleName);
}
