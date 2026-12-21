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
public static class ScreenCapture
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
        var x = NativeMethods.GetSystemMetrics(SmXVirtualScreen);
        var y = NativeMethods.GetSystemMetrics(SmYVirtualScreen);
        var width = NativeMethods.GetSystemMetrics(SmCxVirtualScreen);
        var height = NativeMethods.GetSystemMetrics(SmCyVirtualScreen);

        if (width <= 0 || height <= 0)
        {
            return null;
        }

        var screen = NativeMethods.GetDC(0);
        var memory = NativeMethods.CreateCompatibleDC(screen);
        var bitmap = NativeMethods.CreateCompatibleBitmap(screen, width, height);
        var previous = NativeMethods.SelectObject(memory, bitmap);

        try
        {
            if (!NativeMethods.BitBlt(memory, 0, 0, width, height, screen, x, y, SrcCopy | CaptureBlt))
            {
                return null;
            }

            var info = new NativeMethods.BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<NativeMethods.BITMAPINFOHEADER>(),
                biWidth = width,
                biHeight = -height,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = BiRgb,
            };
            var pixels = new byte[width * height * 4];

            if (NativeMethods.GetDIBits(memory, bitmap, 0, (uint)height, pixels, ref info, DibRgbColors) == 0)
            {
                return null;
            }

            return new Screenshot(new RectInt32(x, y, width, height), pixels);
        }
        finally
        {
            NativeMethods.SelectObject(memory, previous);
            NativeMethods.DeleteObject(bitmap);
            NativeMethods.DeleteDC(memory);
            _ = NativeMethods.ReleaseDC(0, screen);
        }
    }
}
