using System.Runtime.InteropServices;

using Windows.Graphics;

namespace Widi.Services;

/// <summary>
/// The text that was selected in another app and where it is on screen.
/// </summary>
/// <param name="Text">The selected text, or null when nothing could be copied.</param>
/// <param name="Bounds">The screen rectangle of the selection in physical pixels, or null when unknown.</param>
public sealed record CapturedSelection(string? Text, RectInt32? Bounds);

/// <summary>
/// Reads the current selection of the foreground app by simulating Ctrl+C.
/// </summary>
public static class SelectionCapture
{
    private const int VkControl = 0x11;
    private const int VkAlt = 0x12;
    private const int VkD = 0x44;
    private const int VkT = 0x54;
    private const ushort VkUnassigned = 0xE8;

    // Ctrl+C interrupts the running program in a console, so nothing is copied there.
    private static readonly string[] ConsoleWindowClasses = ["ConsoleWindowClass", "CASCADIA_HOSTING_WINDOW_CLASS"];

    /// <summary>
    /// Copies the selection, then restores the previous clipboard text.
    /// </summary>
    /// <param name="selectWordUnderCursor">True to double-click at the pointer first, which selects a word.</param>
    /// <returns>The selected text (null when nothing was copied) and the selection rectangle if known.</returns>
    public static async Task<CapturedSelection> Capture(bool selectWordUnderCursor = false)
    {
        if (ConsoleWindowClasses.Contains(NativeMethods.GetWindowClass(NativeMethods.GetForegroundWindow())))
        {
            Logger.Write("Capture skipped: Ctrl+C would interrupt the program in a console window.");
            return new CapturedSelection(null, null);
        }

        var locating = Task.FromResult<RectInt32?>(null);

        if (selectWordUnderCursor)
        {
            // The user still holds Ctrl+Alt. Tell the target app that the keys were released
            // instead of waiting for the user.
            NeutralizeModifiers();
            await Task.Delay(30);
        }
        else
        {
            // The selection is still intact now. After the modifiers are released some apps switch to key tip mode
            // and no longer report the caret or the focused element.
            locating = SelectionLocator.Locate();

            // Wait for the hotkey modifiers to be released so Ctrl+C is not seen as Ctrl+Alt+C.
            for (var i = 0; i < 40 && (IsDown(VkAlt) || IsDown(VkControl) || IsDown(VkD) || IsDown(VkT)); i++)
            {
                await Task.Delay(25);
            }
        }

        if (selectWordUnderCursor)
        {
            var click = new[] { CreateMouse(2), CreateMouse(4), CreateMouse(2), CreateMouse(4) };
            _ = NativeMethods.SendInput(4, click, Marshal.SizeOf<NativeMethods.INPUT>());
            await Task.Delay(120);
            NativeMethods.GetCursorPos(out var pointer);
            locating = SelectionLocator.Locate(new PointInt32(pointer.X, pointer.Y));
        }

        var oldText = GetClipboardText();
        var sequence = NativeMethods.GetClipboardSequenceNumber();

        string? text = null;

        for (var attempt = 0; attempt < 2 && text is null; attempt++)
        {
            if (attempt == 1)
            {
                // Some apps (Windows 11 Notepad) still show their Alt key tips after the hotkey and ignore Ctrl+C.
                // Escape closes the tips. It is sent only after a failed first try so a normal lookup never sends it.
                _ = NativeMethods.SendInput(
                    2, [CreateKey(0x1B, false), CreateKey(0x1B, true)], Marshal.SizeOf<NativeMethods.INPUT>());
                await Task.Delay(80);
            }

            await SendCtrlC();

            for (var i = 0; i < 20; i++)
            {
                await Task.Delay(25);

                if (NativeMethods.GetClipboardSequenceNumber() != sequence)
                {
                    text = GetClipboardText();
                    break;
                }
            }

            var outcome = text is null ? "unchanged" : $"{text.Length} chars";
            Logger.Write($"Ctrl+C attempt {attempt + 1}: clipboard {outcome}");
        }

        if (text != null && oldText != null)
        {
            SetClipboardText(oldText);
        }

        // The rectangle is searched while Ctrl+C runs, because browsers need a moment
        // to build their accessibility tree.
        var bounds = await locating;
        Logger.Write($"Selection rectangle: {Describe(bounds)}");

        return new CapturedSelection(text, bounds);
    }

    /// <summary>
    /// Stops the menu bar of the target app from activating after a swallowed Alt press. Notepad, Office and Explorer
    /// enter menu mode when they see Alt go down and up with no key between, and then ignore the next Ctrl+C.
    /// Sending an unassigned key (as AutoHotkey does) while Alt is held cancels that.
    /// </summary>
    public static void CancelAltMenu()
    {
        if (!IsDown(VkAlt))
        {
            return;
        }

        _ = NativeMethods.SendInput(
            2,
            [CreateKey(VkUnassigned, false), CreateKey(VkUnassigned, true)],
            Marshal.SizeOf<NativeMethods.INPUT>());
    }

    private static string Describe(RectInt32? bounds)
    {
        return bounds is { } b ? $"{b.X},{b.Y} {b.Width}x{b.Height}" : "not available";
    }

    private static NativeMethods.INPUT CreateMouse(uint flags)
    {
        return new NativeMethods.INPUT
        {
            type = 0,
            u = new NativeMethods.InputUnion { mi = new NativeMethods.MOUSEINPUT { dwFlags = flags } },
        };
    }

    private static NativeMethods.INPUT CreateKey(ushort virtualKey, bool isUp)
    {
        return new NativeMethods.INPUT
        {
            type = 1,
            u = new NativeMethods.InputUnion
            {
                ki = new NativeMethods.KEYBDINPUT { wVk = virtualKey, dwFlags = isUp ? 2u : 0u },
            },
        };
    }

    private static bool IsDown(int virtualKey)
    {
        return (NativeMethods.GetAsyncKeyState(virtualKey) & 0x8000) != 0;
    }

    /// <summary>
    /// Injects key-ups for Ctrl and Alt that are physically still held. The keys are deliberately not pressed again
    /// afterwards. The user may have let go during the capture, and a re-injected key-down would then stay stuck.
    /// The later key-up of the user is harmless.
    /// </summary>
    private static void NeutralizeModifiers()
    {
        var keys = new List<NativeMethods.INPUT>();

        if (IsDown(VkAlt))
        {
            keys.Add(CreateKey(VkUnassigned, false));
            keys.Add(CreateKey(VkUnassigned, true));
            keys.Add(CreateKey(VkAlt, true));
        }

        if (IsDown(VkControl))
        {
            keys.Add(CreateKey(VkControl, true));
        }

        if (keys.Count > 0)
        {
            _ = NativeMethods.SendInput((uint)keys.Count, [.. keys], Marshal.SizeOf<NativeMethods.INPUT>());
        }
    }

    /// <summary>
    /// Sends Ctrl+C one key event at a time because some apps ignore a batch delivered in one instant.
    /// </summary>
    private static async Task SendCtrlC()
    {
        const ushort control = VkControl;
        const ushort keyC = 0x43;
        var steps = new[] { (control, false), (keyC, false), (keyC, true), (control, true) };

        foreach (var (virtualKey, isUp) in steps)
        {
            _ = NativeMethods.SendInput(1, [CreateKey(virtualKey, isUp)], Marshal.SizeOf<NativeMethods.INPUT>());
            await Task.Delay(12);
        }
    }

    private static bool TryOpenClipboard()
    {
        for (var i = 0; i < 10; i++)
        {
            if (NativeMethods.OpenClipboard(0))
            {
                return true;
            }

            Thread.Sleep(10);
        }

        return false;
    }

    private static string? GetClipboardText()
    {
        if (!TryOpenClipboard())
        {
            return null;
        }

        try
        {
            if (!NativeMethods.IsClipboardFormatAvailable(NativeMethods.CF_UNICODETEXT))
            {
                return null;
            }

            var handle = NativeMethods.GetClipboardData(NativeMethods.CF_UNICODETEXT);

            if (handle == 0)
            {
                return null;
            }

            var pointer = NativeMethods.GlobalLock(handle);

            if (pointer == 0)
            {
                return null;
            }

            try
            {
                return Marshal.PtrToStringUni(pointer);
            }
            finally
            {
                NativeMethods.GlobalUnlock(handle);
            }
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    private static void SetClipboardText(string text)
    {
        if (!TryOpenClipboard())
        {
            return;
        }

        try
        {
            NativeMethods.EmptyClipboard();
            var bytes = (text.Length + 1) * 2;
            var handle = NativeMethods.GlobalAlloc(NativeMethods.GMEM_MOVEABLE, (nuint)bytes);

            if (handle == 0)
            {
                return;
            }

            var pointer = NativeMethods.GlobalLock(handle);

            if (pointer == 0)
            {
                NativeMethods.GlobalFree(handle);
                return;
            }

            Marshal.Copy((text + "\0").ToCharArray(), 0, pointer, text.Length + 1);
            NativeMethods.GlobalUnlock(handle);

            if (NativeMethods.SetClipboardData(NativeMethods.CF_UNICODETEXT, handle) == 0)
            {
                NativeMethods.GlobalFree(handle);
            }
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }
}
