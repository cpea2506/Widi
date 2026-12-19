using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using Microsoft.UI.Dispatching;

using Widi.Models;

namespace Widi.Services;

/// <summary>
/// Owns a hidden window that provides the notification area icon and the global Ctrl+Alt+D and Ctrl+Alt+T hotkeys.
/// It also watches for Ctrl+Alt+click. WinUI 3 has no built-in tray support.
/// </summary>
public sealed partial class TrayService : IDisposable
{
    private const int LookupHotkeyId = 1;
    private const int TranslateHotkeyId = 2;
    private const int ScreenshotHotkeyId = 3;
    private const uint TrayCallbackMessage = NativeMethods.WM_APP + 1;
    private const int VkControl = 0x11;
    private const int VkAlt = 0x12;
    private const string WindowClassName = "WidiTrayWindow";

    private static TrayService? instance;

    // The native window keeps only a raw pointer, so this reference prevents the delegate from being collected.
    private readonly NativeMethods.WndProc windowProcedure;
    private readonly nint hwnd;
    private readonly uint taskbarCreatedMessage;
    private readonly DispatcherQueue uiQueue = DispatcherQueue.GetForCurrentThread();
    private readonly CancellationTokenSource cancellation = new();

    private nint icon;
    private uint hookThreadId;
    private nint hook;
    private bool swallowNextButtonUp;
    private int hookCalls;
    private int rawCalls;
    private long lastMouseLookupTick;

    /// <summary>
    /// Initializes a new instance of the <see cref="TrayService"/> class and shows the tray icon.
    /// </summary>
    public TrayService()
    {
        windowProcedure = ProcessWindowMessage;
        instance = this;
        taskbarCreatedMessage = NativeMethods.RegisterWindowMessage("TaskbarCreated");
        var instanceHandle = NativeMethods.GetModuleHandle(null);
        RegisterWindowClass(instanceHandle);
        const uint windowPopupStyle = 0x80000000;
        hwnd = NativeMethods.CreateWindowEx(
            0, WindowClassName, "Widi", windowPopupStyle,
            0, 0, 0, 0, 0, 0, instanceHandle, 0);

        var icons = new nint[1];

        if (NativeMethods.ExtractIconEx(Environment.ProcessPath ?? "", 0, null, icons, 1) > 0)
        {
            icon = icons[0];
        }

        Logger.Write($"Tray window {hwnd}");
        StartMouseHookThread();
        RegisterRawMouse();

        if (!AddIcon())
        {
            _ = RetryAddIcon();
        }
    }

    /// <summary>
    /// Registers the three global shortcuts, replacing the earlier ones.
    /// </summary>
    /// <param name="lookup">The shortcut that looks up the selection.</param>
    /// <param name="translate">The shortcut that translates the selection.</param>
    /// <param name="screenshot">The shortcut that looks up text from a screen region.</param>
    /// <returns>A warning that names the shortcuts another app already uses, or an empty string.</returns>
    public string ApplyHotkeys(Hotkey lookup, Hotkey translate, Hotkey screenshot)
    {
        NativeMethods.UnregisterHotKey(hwnd, LookupHotkeyId);
        NativeMethods.UnregisterHotKey(hwnd, TranslateHotkeyId);
        NativeMethods.UnregisterHotKey(hwnd, ScreenshotHotkeyId);

        var failed = new List<string>();

        foreach (var (id, hotkey) in new[] { (LookupHotkeyId, lookup), (TranslateHotkeyId, translate), (ScreenshotHotkeyId, screenshot) })
        {
            if (!NativeMethods.RegisterHotKey(hwnd, id, hotkey.Modifiers | NativeMethods.MOD_NOREPEAT, hotkey.Key))
            {
                failed.Add(hotkey.ToString());
            }
        }

        Logger.Write($"Hotkeys registered. Failed: {string.Join(", ", failed)}");

        if (failed.Count == 0)
        {
            return "";
        }

        var message = $"{string.Join(", ", failed)} is already used by another app or is not allowed. " +
            "Choose another shortcut in Settings.";
        ShowBalloon("Widi", message);

        return message;
    }

    /// <summary>
    /// Occurs when the user asks to look up the current selection.
    /// </summary>
    public event Action? LookupRequested;

    /// <summary>
    /// Occurs when the user asks to translate the current selection.
    /// </summary>
    public event Action? TranslateRequested;

    /// <summary>
    /// Occurs when the user asks to look up text from a screen region.
    /// </summary>
    public event Action? ScreenshotRequested;

    /// <summary>
    /// Occurs when the user clicks the tray icon with the left button.
    /// </summary>
    public event Action? OpenRequested;

    /// <summary>
    /// Occurs when the tray menu is requested. The arguments are the pointer position in pixels.
    /// </summary>
    public event Action<int, int>? MenuRequested;

    /// <summary>
    /// Occurs when the user Ctrl+Alt+clicks a word.
    /// </summary>
    public event Action? MouseLookupRequested;

    /// <summary>
    /// Gets or sets a value indicating whether Ctrl+Alt+click requests a lookup of the word under the pointer.
    /// </summary>
    public bool MouseLookupEnabled { get; set; }

    /// <summary>
    /// Removes the tray icon, hotkeys and hooks.
    /// </summary>
    public void Dispose()
    {
        cancellation.Cancel();
        cancellation.Dispose();

        if (hookThreadId != 0)
        {
            const uint quitMessage = 0x0012;
            NativeMethods.PostThreadMessage(hookThreadId, quitMessage, 0, 0);
        }

        var data = CreateIconData(0);
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_DELETE, ref data);
        NativeMethods.UnregisterHotKey(hwnd, LookupHotkeyId);
        NativeMethods.UnregisterHotKey(hwnd, TranslateHotkeyId);
        NativeMethods.UnregisterHotKey(hwnd, ScreenshotHotkeyId);
        NativeMethods.DestroyWindow(hwnd);

        if (icon != 0)
        {
            NativeMethods.DestroyIcon(icon);
            icon = 0;
        }
    }

    private unsafe void RegisterWindowClass(nint instanceHandle)
    {
        // The class name is only read during the call, so it is pinned for that long.
        fixed (char* className = WindowClassName)
        {
            var windowClass = new NativeMethods.WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEX>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(windowProcedure),
                hInstance = instanceHandle,
                lpszClassName = (nint)className,
            };
            NativeMethods.RegisterClassEx(ref windowClass);
        }
    }

    private static bool IsDown(int virtualKey)
    {
        return (NativeMethods.GetAsyncKeyState(virtualKey) & 0x8000) != 0;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static nint InvokeMouseHook(int code, nint wParam, nint lParam)
    {
        // An exception must not leave managed code from a native callback.
        try
        {
            return instance?.HandleMouseHook(code, wParam, lParam) ?? 0;
        }
        catch (Exception exception)
        {
            Logger.Write($"Mouse hook failed: {exception}");
            return NativeMethods.CallNextHookEx(0, code, wParam, lParam);
        }
    }

    private static unsafe nint InstallHook()
    {
        var thunk = (nint)(delegate* unmanaged[Stdcall]<int, nint, nint, nint>)&InvokeMouseHook;
        var module = NativeMethods.GetModuleHandle(null);

        return NativeMethods.SetWindowsHookExPtr(NativeMethods.WH_MOUSE_LL, thunk, module, 0);
    }

    private NativeMethods.NOTIFYICONDATA CreateIconData(uint flags)
    {
        var data = new NativeMethods.NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NativeMethods.NOTIFYICONDATA>(),
            hWnd = hwnd,
            uID = 1,
            uFlags = flags,
            uCallbackMessage = TrayCallbackMessage,
            hIcon = icon,
        };
        data.SetTip("Widi");

        return data;
    }

    private bool AddIcon()
    {
        var data = CreateIconData(NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP);
        return NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_ADD, ref data);
    }

    /// <summary>
    /// At sign-in the taskbar may not exist yet, so adding the icon fails. Keep trying until the shell is ready.
    /// </summary>
    private async Task RetryAddIcon()
    {
        Logger.Write("Tray icon could not be added yet. Retrying.");

        try
        {
            for (var i = 0; i < 60; i++)
            {
                await Task.Delay(1000, cancellation.Token);

                if (AddIcon())
                {
                    Logger.Write($"Tray icon added after {i + 1} retries.");
                    return;
                }
            }

            Logger.Write("Tray icon could not be added.");
        }
        catch (OperationCanceledException)
        {
            // The service was disposed while waiting, which is the normal way to stop.
        }
    }

    /// <summary>
    /// Shows a short message from the tray icon.
    /// </summary>
    /// <param name="title">The message title.</param>
    /// <param name="text">The message text.</param>
    public void Notify(string title, string text)
    {
        ShowBalloon(title, text);
    }

    private void ShowBalloon(string title, string text)
    {
        var data = CreateIconData(NativeMethods.NIF_INFO);
        data.SetBalloon(title, text);
        data.dwInfoFlags = NativeMethods.NIIF_WARNING;
        NativeMethods.Shell_NotifyIcon(NativeMethods.NIM_MODIFY, ref data);
    }

    private nint ProcessWindowMessage(nint window, uint message, nint wParam, nint lParam)
    {
        // An exception must not leave managed code from a native callback.
        try
        {
            return DispatchWindowMessage(window, message, wParam, lParam);
        }
        catch (Exception exception)
        {
            Logger.Write($"Window message {message} failed: {exception}");
            return NativeMethods.DefWindowProc(window, message, wParam, lParam);
        }
    }

    private nint DispatchWindowMessage(nint window, uint message, nint wParam, nint lParam)
    {
        if (message == NativeMethods.WM_HOTKEY)
        {
            SelectionCapture.CancelAltMenu();

            if ((int)wParam == LookupHotkeyId)
            {
                LookupRequested?.Invoke();
            }
            else if ((int)wParam == ScreenshotHotkeyId)
            {
                ScreenshotRequested?.Invoke();
            }
            else
            {
                TranslateRequested?.Invoke();
            }

            return 0;
        }

        if (message == TrayCallbackMessage)
        {
            var trayEvent = (uint)(lParam & 0xFFFF);

            if (trayEvent == NativeMethods.WM_LBUTTONUP)
            {
                OpenRequested?.Invoke();
            }
            else if (trayEvent == NativeMethods.WM_RBUTTONUP)
            {
                ShowMenu();
            }

            return 0;
        }

        if (message == NativeMethods.WM_INPUT)
        {
            OnRawInput(lParam);
            return NativeMethods.DefWindowProc(window, message, wParam, lParam);
        }

        if (message == taskbarCreatedMessage && message != 0)
        {
            AddIcon();
            return 0;
        }

        return NativeMethods.DefWindowProc(window, message, wParam, lParam);
    }

    private void ShowMenu()
    {
        NativeMethods.GetCursorPos(out var point);
        NativeMethods.SetForegroundWindow(hwnd);
        MenuRequested?.Invoke(point.X, point.Y);
    }

    /// <summary>
    /// The low-level hook lives on its own thread. Windows silently drops a low-level hook whose callback is not
    /// answered within about 300 ms, which happens whenever the UI thread is busy.
    /// </summary>
    private void StartMouseHookThread()
    {
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            hookThreadId = NativeMethods.GetCurrentThreadId();

            // Windows drops a slow hook, so load and compile everything the callback needs up front.
            HandleMouseHook(-1, 0, 0);
            hook = InstallHook();
            Logger.Write($"Mouse hook handle {hook}");
            ready.Set();

            while (NativeMethods.GetMessage(out var message, 0, 0, 0) > 0)
            {
                NativeMethods.TranslateMessage(ref message);
                NativeMethods.DispatchMessage(ref message);
            }

            Logger.Write("Mouse hook thread exiting");

            if (hook != 0)
            {
                NativeMethods.UnhookWindowsHookEx(hook);
            }
        })
        {
            IsBackground = true,
            Name = "MouseLookupHook",
        };
        thread.Start();
        ready.Wait(2000);
    }

    /// <summary>
    /// Handles Ctrl+Alt+left-click: swallows the click and requests a lookup while the keys are held.
    /// </summary>
    private nint HandleMouseHook(int code, nint wParam, nint lParam)
    {
        if (code >= 0 && Interlocked.Increment(ref hookCalls) == 1)
        {
            Logger.Write("Mouse hook callback invoked (first call)");
        }

        if (code >= 0 && MouseLookupEnabled)
        {
            var message = (uint)wParam;

            if (message == NativeMethods.WM_LBUTTONDOWN && IsDown(VkControl) && IsDown(VkAlt))
            {
                swallowNextButtonUp = true;
                uiQueue.TryEnqueue(() => FireMouseLookup("hook"));

                return 1;
            }

            if (message == NativeMethods.WM_LBUTTONUP && swallowNextButtonUp)
            {
                swallowNextButtonUp = false;
                return 1;
            }
        }

        return NativeMethods.CallNextHookEx(hook, code, wParam, lParam);
    }

    /// <summary>
    /// The hook and raw input can both report one click. Only the first report within 500 ms counts.
    /// </summary>
    private void FireMouseLookup(string source)
    {
        if (Environment.TickCount64 - lastMouseLookupTick < 500)
        {
            return;
        }

        lastMouseLookupTick = Environment.TickCount64;
        Logger.Write($"Mouse lookup via {source}");
        MouseLookupRequested?.Invoke();
    }

    /// <summary>
    /// Fallback for environments where the low-level hook is never called. Raw input is delivered to this window
    /// even when another app has focus. It does not swallow the click.
    /// </summary>
    private void RegisterRawMouse()
    {
        const uint inputSink = 0x100;
        var devices = new[]
        {
            new NativeMethods.RAWINPUTDEVICE { usUsagePage = 1, usUsage = 2, dwFlags = inputSink, hwndTarget = hwnd },
        };
        var size = (uint)Marshal.SizeOf<NativeMethods.RAWINPUTDEVICE>();
        var registered = NativeMethods.RegisterRawInputDevices(devices, 1, size);

        Logger.Write($"Raw mouse input registered: {registered}");
    }

    private void OnRawInput(nint rawInputHandle)
    {
        if (Interlocked.Increment(ref rawCalls) == 1)
        {
            Logger.Write($"Raw input received (first WM_INPUT). Lookup enabled: {MouseLookupEnabled}");
        }

        if (!MouseLookupEnabled)
        {
            return;
        }

        const uint inputCommand = 0x10000003;
        const uint headerSize = 24;
        var size = (uint)Marshal.SizeOf<NativeMethods.RAWMOUSEINPUT>();
        var copied = NativeMethods.GetRawInputData(rawInputHandle, inputCommand, out var mouse, ref size, headerSize);

        if (copied == uint.MaxValue || mouse.dwType != 0)
        {
            return;
        }

        var isLeftDown = (mouse.usButtonFlags & 0x1) != 0;

        if (isLeftDown && IsDown(VkControl) && IsDown(VkAlt))
        {
            _ = RunRawFallback();
        }
    }

    /// <summary>
    /// Raw input arrives before the hook. Give the hook, which also swallows the click, time to report first.
    /// </summary>
    private async Task RunRawFallback()
    {
        var started = Environment.TickCount64;

        try
        {
            await Task.Delay(150, cancellation.Token);
        }
        catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException)
        {
            // The service was disposed while waiting.
            return;
        }

        if (lastMouseLookupTick < started)
        {
            FireMouseLookup("raw input");
        }
    }
}
