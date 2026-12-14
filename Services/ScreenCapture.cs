using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;

using Windows.Graphics;
using Windows.Graphics.Imaging;

namespace Widi.Services;

/// <summary>
/// A frozen copy of the whole virtual screen (all monitors) in physical pixels.
/// </summary>
/// <param name="Bounds">The position and size of the virtual screen in physical pixels.</param>
/// <param name="Pixels">The BGRA pixel data, four bytes per pixel, top row first.</param>
public sealed record Screenshot(RectInt32 Bounds, byte[] Pixels)
{
    /// <summary>
    /// Copies a region into a bitmap that the OCR engine can read.
    /// </summary>
    /// <param name="region">The region in physical pixels, relative to the top left corner of the screenshot.</param>
    /// <returns>The cropped bitmap, or null when the region is empty.</returns>
    public SoftwareBitmap? Crop(RectInt32 region)
    {
        var x = Math.Clamp(region.X, 0, Bounds.Width);
        var y = Math.Clamp(region.Y, 0, Bounds.Height);
        var width = Math.Min(region.Width, Bounds.Width - x);
        var height = Math.Min(region.Height, Bounds.Height - y);

        if (width <= 0 || height <= 0)
        {
            return null;
        }

        var cropped = new byte[width * height * 4];

        for (var row = 0; row < height; row++)
        {
            Buffer.BlockCopy(Pixels, ((y + row) * Bounds.Width + x) * 4, cropped, row * width * 4, width * 4);
        }

        return SoftwareBitmap.CreateCopyFromBuffer(
            cropped.AsBuffer(), BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Ignore);
    }
}

/// <summary>
/// Copies the screen with GDI, which needs no capture permission and works on every Windows version.
/// </summary>
public static partial class ScreenCapture
{
    private const int SmXVirtualScreen = 76;
    private const int SmYVirtualScreen = 77;
    private const int SmCxVirtualScreen = 78;
    private const int SmCyVirtualScreen = 79;
    private const uint SrcCopy = 0x00CC0020;
    private const uint CaptureBlt = 0x40000000;
    private const uint BiRgb = 0;
    private const uint DibRgbColors = 0;

    /// <summary>
    /// Copies the whole virtual screen.
    /// </summary>
    /// <returns>The screenshot, or null when Windows refused to copy the screen.</returns>
    public static Screenshot? Capture()
    {
        var x = GetSystemMetrics(SmXVirtualScreen);
        var y = GetSystemMetrics(SmYVirtualScreen);
        var width = GetSystemMetrics(SmCxVirtualScreen);
        var height = GetSystemMetrics(SmCyVirtualScreen);

        if (width <= 0 || height <= 0)
        {
            return null;
        }

        var screen = GetDC(0);
        var memory = CreateCompatibleDC(screen);
        var bitmap = CreateCompatibleBitmap(screen, width, height);
        var previous = SelectObject(memory, bitmap);

        try
        {
            if (!BitBlt(memory, 0, 0, width, height, screen, x, y, SrcCopy | CaptureBlt))
            {
                return null;
            }

            var info = new BitmapInfoHeader
            {
                Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
                Width = width,
                Height = -height,
                Planes = 1,
                BitCount = 32,
                Compression = BiRgb,
            };
            var pixels = new byte[width * height * 4];

            if (GetDIBits(memory, bitmap, 0, (uint)height, pixels, ref info, DibRgbColors) == 0)
            {
                return null;
            }

            return new Screenshot(new RectInt32(x, y, width, height), pixels);
        }
        finally
        {
            SelectObject(memory, previous);
            DeleteObject(bitmap);
            DeleteDC(memory);
            _ = ReleaseDC(0, screen);
        }
    }

    [LibraryImport("user32.dll")]
    private static partial int GetSystemMetrics(int index);

    [LibraryImport("user32.dll")]
    private static partial nint GetDC(nint window);

    [LibraryImport("user32.dll")]
    private static partial int ReleaseDC(nint window, nint context);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateCompatibleDC(nint context);

    [LibraryImport("gdi32.dll")]
    private static partial nint CreateCompatibleBitmap(nint context, int width, int height);

    [LibraryImport("gdi32.dll")]
    private static partial nint SelectObject(nint context, nint handle);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool BitBlt(
        nint destination, int x, int y, int width, int height, nint source, int sourceX, int sourceY, uint operation);

    [LibraryImport("gdi32.dll")]
    private static partial int GetDIBits(
        nint context, nint bitmap, uint start, uint lines, [Out] byte[] bits, ref BitmapInfoHeader info, uint usage);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteObject(nint handle);

    [LibraryImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeleteDC(nint context);

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ColorsUsed;
        public uint ColorsImportant;
    }
}
