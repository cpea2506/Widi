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
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkAlt = 0x12;
    private const int VkLeftWindows = 0x5B;
    private const int VkRightWindows = 0x5C;
    private const ushort VkUnassigned = 0xE8;

    // Ctrl+C interrupts the running program in a console, so nothing is copied there.
    private static readonly string[] ConsoleWindowClasses = ["ConsoleWindowClass", "CASCADIA_HOSTING_WINDOW_CLASS"];

    /// <summary>
    /// Copies the selection, then restores the previous clipboard contents.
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
            for (var i = 0; i < 40 && IsAnyModifierDown(); i++)
            {
                await Task.Delay(25);
            }
        }

        if (selectWordUnderCursor)
        {
            var click = new[] { CreateMouse(2), CreateMouse(4), CreateMouse(2), CreateMouse(4) };
            SendInputs(click);
            await Task.Delay(120);
            NativeMethods.GetCursorPos(out var pointer);
            locating = SelectionLocator.Locate(new PointInt32(pointer.X, pointer.Y));
        }

        var snapshot = await ClipboardSnapshot.Save();
        var sequence = NativeMethods.GetClipboardSequenceNumber();

        string? text = null;

        for (var attempt = 0; attempt < 2 && text is null; attempt++)
        {
            if (attempt == 1)
            {
                // Some apps (Windows 11 Notepad) still show their Alt key tips after the hotkey and ignore Ctrl+C.
                // Escape closes the tips. It is sent only after a failed first try so a normal lookup never sends it.
                SendInputs([CreateKey(0x1B, false), CreateKey(0x1B, true)]);
                await Task.Delay(80);
            }

            await SendCtrlC();

            for (var i = 0; i < 20; i++)
            {
                await Task.Delay(25);

                if (NativeMethods.GetClipboardSequenceNumber() != sequence)
                {
                    text = await GetClipboardText();
                    break;
                }
            }

            var outcome = text is null ? "unchanged" : $"{text.Length} chars";
            Logger.Write($"Ctrl+C attempt {attempt + 1}: clipboard {outcome}");
        }

        // The clipboard may have changed without text, for example when an image was copied.
        if (snapshot is not null && NativeMethods.GetClipboardSequenceNumber() != sequence)
        {
            await snapshot.Restore();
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
        if (!NativeMethods.IsKeyDown(VkAlt))
        {
            return;
        }

        SendInputs([CreateKey(VkUnassigned, false), CreateKey(VkUnassigned, true)]);
    }

    private static void SendInputs(ReadOnlySpan<NativeMethods.INPUT> inputs)
    {
        _ = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeMethods.INPUT>());
    }

    private static bool IsAnyModifierDown()
    {
        return NativeMethods.IsKeyDown(VkControl)
            || NativeMethods.IsKeyDown(VkAlt)
            || NativeMethods.IsKeyDown(VkShift)
            || NativeMethods.IsKeyDown(VkLeftWindows)
            || NativeMethods.IsKeyDown(VkRightWindows);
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

    /// <summary>
    /// Injects key-ups for Ctrl and Alt that are physically still held. The keys are deliberately not pressed again
    /// afterwards. The user may have let go during the capture, and a re-injected key-down would then stay stuck.
    /// The later key-up of the user is harmless.
    /// </summary>
    private static void NeutralizeModifiers()
    {
        var keys = new List<NativeMethods.INPUT>();

        if (NativeMethods.IsKeyDown(VkAlt))
        {
            keys.Add(CreateKey(VkUnassigned, false));
            keys.Add(CreateKey(VkUnassigned, true));
            keys.Add(CreateKey(VkAlt, true));
        }

        if (NativeMethods.IsKeyDown(VkControl))
        {
            keys.Add(CreateKey(VkControl, true));
        }

        if (keys.Count > 0)
        {
            SendInputs(keys.ToArray());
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
            SendInputs([CreateKey(virtualKey, isUp)]);
            await Task.Delay(12);
        }
    }

    private static async Task<string?> GetClipboardText()
    {
        if (!await ClipboardSnapshot.TryOpen())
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
}
