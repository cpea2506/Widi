using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

using Microsoft.UI.Windowing;

using Windows.Graphics;

namespace Widi.Services;

/// <summary>
/// Finds where the selected text of the foreground app is on screen.
/// </summary>
public static class SelectionLocator
{
    private const int TextPatternId = 10014;
    private const int TextPattern2Id = 10024;
    private const int BoundingRectanglePropertyId = 30001;
    private const int CharacterUnit = 0;
    private const uint CaretObjectId = 0xFFFFFFF8;
    private const int TimeoutMilliseconds = 900;
    private const int ChromiumTimeoutMilliseconds = 3000;
    private const int MaxDistanceFromClick = 200;

    // Editors that keep the text in a hidden box. Their accessibility data does not describe the real selection.
    private static readonly string[] UnreliableEditors = ["Code", "Code - Insiders", "Cursor", "VSCodium"];

    // Chromium builds its accessibility tree only after an assistive tool asked for it, so early attempts may fail.
    private static readonly int[] ChromiumRetryDelays = [150, 400, 900];

    /// <summary>
    /// Finds the screen rectangle of the current selection.
    /// </summary>
    /// <param name="clickPoint">The click point of a Ctrl+Alt+click lookup, or null for a hotkey lookup.</param>
    /// <returns>The rectangle in physical pixels, or null when the app does not expose a usable one.</returns>
    public static async Task<RectInt32?> Locate(PointInt32? clickPoint = null)
    {
        var isChromium = IsChromiumWindow();

        if (UnreliableEditors.Contains(GetForegroundProcessName()))
        {
            Logger.Write("Selection rectangle: skipped because the editor does not expose the real selection.");
            return null;
        }

        // UI Automation calls cross process boundaries, so a hung app must not block the lookup.
        var task = Task.Run(async () =>
        {
            var found = FindBounds(clickPoint);

            foreach (var delay in ChromiumRetryDelays)
            {
                if (found is not null || !isChromium)
                {
                    break;
                }

                await Task.Delay(delay);
                found = FindBounds(clickPoint);
            }

            return found;
        });

        var timeout = isChromium ? ChromiumTimeoutMilliseconds : TimeoutMilliseconds;

        LocatedSelection? located;
        try
        {
            located = await task.WaitAsync(TimeSpan.FromMilliseconds(timeout));
        }
        catch (TimeoutException)
        {
            located = null;
        }

        if (located is null)
        {
            Logger.Write("Selection rectangle: no step produced a result in time.");
            return null;
        }

        Logger.Write($"Selection rectangle from step '{located.Step}'.");

        return located.Bounds;
    }

    private static bool IsChromiumWindow()
    {
        var className = GetWindowClass(NativeMethods.GetForegroundWindow());
        return className.StartsWith("Chrome_WidgetWin", StringComparison.Ordinal);
    }

    private static string GetForegroundProcessName()
    {
        _ = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out var processId);

        try
        {
            using var process = System.Diagnostics.Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch (ArgumentException)
        {
            // The process ended while it was looked up.
            return "";
        }
    }

    private static string GetWindowClass(nint hwnd)
    {
        Span<char> name = stackalloc char[128];
        var length = NativeMethods.GetClassName(hwnd, name);

        return new string(name[..length]);
    }

    // Trimming removes the unused-looking placeholder members of the COM interfaces, which shifts the vtable slots.
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(IUIAutomation))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(IUIAutomationElement))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(IUIAutomationTextPattern))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(IUIAutomationTextPattern2))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(IUIAutomationTextRangeArray))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(IUIAutomationTextRange))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(IAccessible))]
    private static LocatedSelection? FindBounds(PointInt32? clickPoint)
    {
        WakeUpBrowserAccessibility();

        IUIAutomationElement? focused = null;
        IUIAutomationTextPattern? textPattern = null;

        try
        {
            var automation = (IUIAutomation)new CUIAutomation();
            focused = FindFocusedElement(automation);
            textPattern = GetPattern<IUIAutomationTextPattern>(focused, TextPatternId);
        }
        catch (Exception exception)
        {
            Logger.Write($"UI Automation is not available: {exception.Message}");
        }

        var steps = new (string Name, Func<RectInt32?> Run)[]
        {
            ("UIA selection", () => FromSelection(textPattern, false)),
            ("UIA selection expanded by one character", () => FromSelection(textPattern, true)),
            ("UIA caret range", () => FromCaretRange(focused)),
            ("MSAA caret", FromAccessibleCaret),
            ("Win32 caret", FromWin32Caret),
            ("UIA focused element", () => FromElementBounds(focused)),
        };

        foreach (var (name, run) in steps)
        {
            try
            {
                if (run() is { } bounds && IsPlausible(bounds, clickPoint))
                {
                    return new LocatedSelection(bounds, name);
                }
            }
            catch (Exception exception)
            {
                Logger.Write($"Selection step '{name}' failed: {exception.Message}");
            }
        }

        return null;
    }

    /// <summary>
    /// Asking the render window for its accessible object makes Chromium based apps and Firefox build the tree.
    /// It only reads state and changes no setting.
    /// </summary>
    private static void WakeUpBrowserAccessibility()
    {
        const uint getObjectMessage = 0x003D;
        const int clientObjectId = -4;
        const uint abortIfHung = 2;

        if (!IsChromiumWindow())
        {
            return;
        }

        var foreground = NativeMethods.GetForegroundWindow();
        var render = NativeMethods.FindWindowEx(foreground, 0, "Chrome_RenderWidgetHostHWND", null);

        if (render != 0)
        {
            NativeMethods.SendMessageTimeout(render, getObjectMessage, 0, clientObjectId, abortIfHung, 300, out _);
        }
    }

    private static T? GetPattern<T>(IUIAutomationElement? element, int patternId)
        where T : class
    {
        if (element is null)
        {
            return null;
        }

        element.GetCurrentPattern(patternId, out var pattern);

        return pattern as T;
    }

    private static RectInt32? FromSelection(IUIAutomationTextPattern? textPattern, bool expandByCharacter)
    {
        var ranges = textPattern?.GetSelection();

        if (ranges is null || ranges.Length == 0)
        {
            return null;
        }

        var range = ranges.GetElement(0);

        if (expandByCharacter)
        {
            // A collapsed selection (only a caret) has no rectangle, but the character next to it does.
            range = range.Clone();
            range.ExpandToEnclosingUnit(CharacterUnit);
        }

        return LastRectangle(range.GetBoundingRectangles());
    }

    private static RectInt32? FromCaretRange(IUIAutomationElement? focused)
    {
        var pattern = GetPattern<IUIAutomationTextPattern2>(focused, TextPattern2Id);

        if (pattern is null)
        {
            return null;
        }

        pattern.GetCaretRange(out var isActive, out var range);

        if (isActive == 0)
        {
            return null;
        }

        return LastRectangle(range.GetBoundingRectangles());
    }

    private static RectInt32? FromAccessibleCaret()
    {
        // Chromium based apps report the position of a hidden text box, which does not follow the caret.
        if (IsChromiumWindow())
        {
            return null;
        }

        var info = GetGuiThreadInfo();

        if (info.hwndFocus == 0)
        {
            return null;
        }

        var accessibleId = typeof(IAccessible).GUID;

        if (AccessibleObjectFromWindow(info.hwndFocus, CaretObjectId, ref accessibleId, out var accessible) != 0
            || accessible is not IAccessible caret)
        {
            return null;
        }

        caret.accLocation(out var x, out var y, out var width, out var height, 0);

        return new RectInt32(x, y, width, height);
    }

    private static RectInt32? FromWin32Caret()
    {
        var info = GetGuiThreadInfo();

        if (info.hwndCaret == 0)
        {
            return null;
        }

        var topLeft = new NativeMethods.POINT { X = info.rcCaret.left, Y = info.rcCaret.top };
        var bottomRight = new NativeMethods.POINT { X = info.rcCaret.right, Y = info.rcCaret.bottom };

        if (!NativeMethods.ClientToScreen(info.hwndCaret, ref topLeft)
            || !NativeMethods.ClientToScreen(info.hwndCaret, ref bottomRight))
        {
            return null;
        }

        return new RectInt32(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
    }

    /// <summary>
    /// A small input box is a fair anchor. A window sized control puts the popup too far away.
    /// </summary>
    private static RectInt32? FromElementBounds(IUIAutomationElement? focused)
    {
        if (focused is null || focused.GetCurrentPropertyValue(BoundingRectanglePropertyId) is not double[] rectangle
            || rectangle.Length < 4)
        {
            return null;
        }

        var bounds = new RectInt32((int)rectangle[0], (int)rectangle[1], (int)rectangle[2], (int)rectangle[3]);
        var area = DisplayArea.GetFromPoint(new PointInt32(bounds.X, bounds.Y), DisplayAreaFallback.Nearest).WorkArea;

        if (bounds.Height > area.Height / 4)
        {
            return null;
        }

        return new RectInt32(bounds.X, bounds.Y + bounds.Height, 0, 0);
    }

    /// <summary>
    /// Reads the last rectangle (four doubles: x, y, width, height), which ends the selection.
    /// </summary>
    private static RectInt32? LastRectangle(double[] rectangles)
    {
        if (rectangles.Length < 4)
        {
            return null;
        }

        var last = rectangles.Length - 4;
        return new RectInt32(
            (int)rectangles[last], (int)rectangles[last + 1], (int)rectangles[last + 2], (int)rectangles[last + 3]);
    }

    private static bool IsPlausible(RectInt32 bounds, PointInt32? clickPoint)
    {
        if (bounds.Width < 0 || bounds.Height < 0 || (bounds.Width == 0 && bounds.Height == 0 && bounds.Y == 0))
        {
            return false;
        }

        var center = new PointInt32(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        var display = DisplayArea.GetFromPoint(center, DisplayAreaFallback.None);

        if (display is null)
        {
            return false;
        }

        // A rectangle far larger than the screen comes from a broken or virtual coordinate space.
        if (bounds.Width > display.WorkArea.Width * 3 / 2 || bounds.Height > display.WorkArea.Height * 3 / 2)
        {
            return false;
        }

        // The click point is exact, so a rectangle is only useful when it is near it.
        return clickPoint is not { } click || DistanceToRectangle(bounds, click) <= MaxDistanceFromClick;
    }

    private static int DistanceToRectangle(RectInt32 bounds, PointInt32 point)
    {
        var dx = Math.Max(Math.Max(bounds.X - point.X, 0), point.X - (bounds.X + bounds.Width));
        var dy = Math.Max(Math.Max(bounds.Y - point.Y, 0), point.Y - (bounds.Y + bounds.Height));

        return (int)Math.Sqrt((dx * dx) + (dy * dy));
    }

    private static NativeMethods.GUITHREADINFO GetGuiThreadInfo()
    {
        var threadId = NativeMethods.GetWindowThreadProcessId(NativeMethods.GetForegroundWindow(), out _);
        var info = new NativeMethods.GUITHREADINFO { cbSize = (uint)Marshal.SizeOf<NativeMethods.GUITHREADINFO>() };

        NativeMethods.GetGUIThreadInfo(threadId, ref info);

        return info;
    }

    /// <summary>
    /// The focused element is sometimes not reported to a packaged app, so the window that has the keyboard focus is
    /// used as a second source.
    /// </summary>
    private static IUIAutomationElement? FindFocusedElement(IUIAutomation automation)
    {
        try
        {
            return automation.GetFocusedElement();
        }
        catch (NullReferenceException)
        {
            // The marshaller throws this when the call succeeds but reports no element.
        }

        var info = GetGuiThreadInfo();
        return info.hwndFocus == 0 ? null : automation.ElementFromHandle(info.hwndFocus);
    }

    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(
        nint hwnd, uint objectId, ref Guid interfaceId, [MarshalAs(UnmanagedType.Interface)] out object accessible);

    private sealed record LocatedSelection(RectInt32 Bounds, string Step);

    // The members below declare only the vtable slots that are called. The placeholder methods keep the slot order.
    [ComImport]
    [Guid("ff48dba4-60ef-4201-aa87-54103eef594e")]
    private class CUIAutomation
    {
    }

    [ComImport]
    [Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomation
    {
        void CompareElements();

        void CompareRuntimeIds();

        void GetRootElement();

        IUIAutomationElement ElementFromHandle(nint hwnd);

        void ElementFromPoint();

        IUIAutomationElement GetFocusedElement();
    }

    [ComImport]
    [Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationElement
    {
        void SetFocus();

        void GetRuntimeId();

        void FindFirst();

        void FindAll();

        void FindFirstBuildCache();

        void FindAllBuildCache();

        void BuildUpdatedCache();

        [return: MarshalAs(UnmanagedType.Struct)]
        object GetCurrentPropertyValue(int propertyId);

        void GetCurrentPropertyValueEx();

        void GetCachedPropertyValue();

        void GetCachedPropertyValueEx();

        void GetCurrentPatternAs();

        void GetCachedPatternAs();

        void GetCurrentPattern(int patternId, [MarshalAs(UnmanagedType.IUnknown)] out object pattern);
    }

    [ComImport]
    [Guid("32eba289-3583-42c9-9c59-3b6d9a1e9b6a")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationTextPattern
    {
        void RangeFromPoint();

        void RangeFromChild();

        IUIAutomationTextRangeArray GetSelection();
    }

    [ComImport]
    [Guid("506a921a-fcc9-409f-b23b-37eb74106872")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationTextPattern2
    {
        void RangeFromPoint();

        void RangeFromChild();

        void GetSelection();

        void GetVisibleRanges();

        void GetDocumentRange();

        void GetSupportedTextSelection();

        void RangeFromAnnotation();

        void GetCaretRange(out int isActive, out IUIAutomationTextRange range);
    }

    [ComImport]
    [Guid("ce4ae76a-e717-4c98-81ea-47371d028eb6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationTextRangeArray
    {
        int Length { get; }

        IUIAutomationTextRange GetElement(int index);
    }

    [ComImport]
    [Guid("a543cc6a-f4ae-494b-8239-c814481187a8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationTextRange
    {
        IUIAutomationTextRange Clone();

        void Compare();

        void CompareEndpoints();

        void ExpandToEnclosingUnit(int unit);

        void FindAttribute();

        void FindText();

        void GetAttributeValue();

        [return: MarshalAs(UnmanagedType.SafeArray, SafeArraySubType = VarEnum.VT_R8)]
        double[] GetBoundingRectangles();
    }

    [ComImport]
    [Guid("618736e0-3c3d-11cf-810c-00aa00389b71")]
    [InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    private interface IAccessible
    {
        [DispId(-5015)]
        void accLocation(
            out int left, out int top, out int width, out int height, [MarshalAs(UnmanagedType.Struct)] object child);
    }
}
