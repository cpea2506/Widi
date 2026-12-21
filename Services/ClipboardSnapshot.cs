using System.Runtime.InteropServices;

namespace Widi.Services;

/// <summary>
/// The contents of the clipboard, so that they can be put back after the clipboard was used for a copy.
/// </summary>
internal sealed class ClipboardSnapshot
{
    private readonly List<(uint Format, byte[] Data)> entries;

    private ClipboardSnapshot(List<(uint Format, byte[] Data)> entries)
    {
        this.entries = entries;
    }

    /// <summary>
    /// Reads every format of the clipboard that is kept in global memory.
    /// </summary>
    /// <returns>The snapshot, or null when the clipboard could not be opened.</returns>
    public static async Task<ClipboardSnapshot?> Save()
    {
        if (!await TryOpen())
        {
            return null;
        }

        try
        {
            var entries = new List<(uint Format, byte[] Data)>();
            var format = NativeMethods.EnumClipboardFormats(0);

            while (format != 0)
            {
                if (!IsHandleFormat(format) && ReadFormat(format) is { } data)
                {
                    entries.Add((format, data));
                }

                format = NativeMethods.EnumClipboardFormats(format);
            }

            return new ClipboardSnapshot(entries);
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    /// <summary>
    /// Opens the clipboard, retrying for a moment because another app may hold it.
    /// </summary>
    /// <returns>True when the clipboard is open and the caller must close it.</returns>
    public static async Task<bool> TryOpen()
    {
        for (var i = 0; i < 10; i++)
        {
            if (NativeMethods.OpenClipboard(0))
            {
                return true;
            }

            await Task.Delay(10);
        }

        return false;
    }

    /// <summary>
    /// Replaces the current clipboard contents with the saved ones.
    /// </summary>
    /// <returns>A task that completes when the clipboard is written.</returns>
    public async Task Restore()
    {
        if (!await TryOpen())
        {
            return;
        }

        try
        {
            NativeMethods.EmptyClipboard();

            foreach (var (format, data) in entries)
            {
                WriteFormat(format, data);
            }
        }
        finally
        {
            NativeMethods.CloseClipboard();
        }
    }

    // These formats are GDI handles or app-defined handles, not global memory. Windows derives the bitmap formats
    // from the DIB formats, which are saved.
    private static bool IsHandleFormat(uint format)
    {
        return format is NativeMethods.CF_BITMAP or NativeMethods.CF_METAFILEPICT or NativeMethods.CF_PALETTE
            or NativeMethods.CF_ENHMETAFILE or (>= 0x80 and <= 0x8E) or (>= 0x200 and <= 0x3FF);
    }

    private static byte[]? ReadFormat(uint format)
    {
        var handle = NativeMethods.GetClipboardData(format);

        if (handle == 0)
        {
            return null;
        }

        var size = (int)NativeMethods.GlobalSize(handle);
        var pointer = NativeMethods.GlobalLock(handle);

        if (size == 0 || pointer == 0)
        {
            return null;
        }

        try
        {
            var data = new byte[size];

            Marshal.Copy(pointer, data, 0, size);
            return data;
        }
        finally
        {
            NativeMethods.GlobalUnlock(handle);
        }
    }

    private static void WriteFormat(uint format, byte[] data)
    {
        var handle = NativeMethods.GlobalAlloc(NativeMethods.GMEM_MOVEABLE, (nuint)data.Length);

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

        Marshal.Copy(data, 0, pointer, data.Length);
        NativeMethods.GlobalUnlock(handle);

        if (NativeMethods.SetClipboardData(format, handle) == 0)
        {
            NativeMethods.GlobalFree(handle);
        }
    }
}
