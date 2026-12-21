using System.Runtime.InteropServices;

namespace Widi.Services;

/// <summary>
/// Native and COM declarations of the selection locator.
/// </summary>
public static partial class SelectionLocator
{
    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(
        nint hwnd, uint objectId, ref Guid interfaceId, [MarshalAs(UnmanagedType.Interface)] out object accessible);

    [DllImport("oleacc.dll")]
    private static extern int AccessibleChildren(
        IVtableAccessible container,
        int start,
        int count,
        [Out, MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.Struct)] object[] children,
        out int obtained);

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

        void GetRootElementBuildCache();

        void ElementFromHandleBuildCache();

        void ElementFromPointBuildCache();

        void GetFocusedElementBuildCache();

        void CreateTreeWalker();

        IUIAutomationTreeWalker get_ControlViewWalker();
    }

    [ComImport]
    [Guid("4042c624-389c-4afc-a630-9df854a541fc")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IUIAutomationTreeWalker
    {
        IUIAutomationElement GetParentElement(IUIAutomationElement element);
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

    // Firefox does not answer the late bound calls of IAccessible, so this declares it with its vtable slots.
    [ComImport]
    [Guid("618736e0-3c3d-11cf-810c-00aa00389b71")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IVtableAccessible
    {
        void GetTypeInfoCount();

        void GetTypeInfo();

        void GetIDsOfNames();

        void Invoke();

        [PreserveSig]
        int get_accParent([MarshalAs(UnmanagedType.IDispatch)] out object parent);

        [PreserveSig]
        int get_accChildCount(out int count);

        void get_accChild();

        void get_accName();

        void get_accValue();

        void get_accDescription();

        [PreserveSig]
        int get_accRole(
            [MarshalAs(UnmanagedType.Struct)] object child, [MarshalAs(UnmanagedType.Struct)] out object role);

        [PreserveSig]
        int get_accState(
            [MarshalAs(UnmanagedType.Struct)] object child, [MarshalAs(UnmanagedType.Struct)] out object state);

        void get_accHelp();

        void get_accHelpTopic();

        void get_accKeyboardShortcut();

        [PreserveSig]
        int get_accFocus([MarshalAs(UnmanagedType.Struct)] out object focus);
    }

    [ComImport]
    [Guid("6D5140C1-7436-11CE-8034-00AA006009FA")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAccessibleServiceProvider
    {
        [PreserveSig]
        int QueryService(
            ref Guid service, ref Guid interfaceId, [MarshalAs(UnmanagedType.Interface)] out object result);
    }

    // COM interop does not inherit vtable slots, so this lists those of IAccessibleText and IAccessibleHypertext.
    // Firefox implements both on every object that has text.
    [ComImport]
    [Guid("6B4F8BBF-F1F2-418A-B35E-A195BC4103B9")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAccessibleHypertext
    {
        void addSelection();

        void get_attributes();

        void get_caretOffset();

        [PreserveSig]
        int get_characterExtents(
            int offset, int coordinateType, out int x, out int y, out int width, out int height);

        [PreserveSig]
        int get_nSelections(out int count);

        void get_offsetAtPoint();

        [PreserveSig]
        int get_selection(int index, out int start, out int end);

        void get_text();

        void get_textBeforeOffset();

        void get_textAfterOffset();

        void get_textAtOffset();

        void removeSelection();

        void setCaretOffset();

        void setSelection();

        void get_nCharacters();

        void scrollSubstringTo();

        void scrollSubstringToPoint();

        void get_newText();

        void get_oldText();

        void get_nHyperlinks();

        [PreserveSig]
        int get_hyperlink(int index, [MarshalAs(UnmanagedType.IUnknown)] out object link);

        [PreserveSig]
        int get_hyperlinkIndex(int characterIndex, out int index);
    }
}
