using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace Widi.Services;

/// <summary>
/// Reads text from a part of a screenshot with the OCR engine that is built into Windows.
/// </summary>
public static class ScreenTextReader
{
    private const int MinHeight = 48;
    private const int MaxScale = 4;

    /// <summary>
    /// Recognizes the text in a region of the screenshot.
    /// </summary>
    /// <param name="shot">The screenshot.</param>
    /// <param name="region">The region in physical pixels, relative to the screenshot.</param>
    /// <param name="languageCodes">The languages to try, best first. The Windows profile languages come last.</param>
    /// <returns>The text on one line, or an empty string when nothing was recognized.</returns>
    public static async Task<string> Read(Screenshot shot, RectInt32 region, IEnumerable<string> languageCodes)
    {
        using var cropped = shot.Crop(region);

        if (cropped is null)
        {
            return "";
        }

        var engine = CreateEngine(languageCodes);

        if (engine is null)
        {
            return "";
        }

        // Small text is read badly, so enlarge short regions before recognition.
        var scale = Math.Clamp((int)Math.Ceiling((double)MinHeight / cropped.PixelHeight), 1, MaxScale);
        var maxSize = (int)OcrEngine.MaxImageDimension;

        scale = Math.Min(scale, Math.Max(1, maxSize / Math.Max(cropped.PixelWidth, cropped.PixelHeight)));

        using var image = scale == 1 ? cropped : await Enlarge(cropped, scale);
        var result = await engine.RecognizeAsync(image);

        return string.Join(" ", result.Lines.Select(line => line.Text)).Trim();
    }

    private static OcrEngine? CreateEngine(IEnumerable<string> languageCodes)
    {
        foreach (var code in languageCodes)
        {
            try
            {
                var language = new Windows.Globalization.Language(code);

                if (OcrEngine.IsLanguageSupported(language))
                {
                    var engine = OcrEngine.TryCreateFromLanguage(language);

                    if (engine is not null)
                    {
                        return engine;
                    }
                }
            }
            catch (ArgumentException)
            {
                // The service language code is not a valid Windows language tag. Try the next one.
            }
        }

        return OcrEngine.TryCreateFromUserProfileLanguages();
    }

    private static async Task<SoftwareBitmap> Enlarge(SoftwareBitmap source, int scale)
    {
        using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);

        encoder.SetSoftwareBitmap(source);
        encoder.BitmapTransform.ScaledWidth = (uint)(source.PixelWidth * scale);
        encoder.BitmapTransform.ScaledHeight = (uint)(source.PixelHeight * scale);
        encoder.BitmapTransform.InterpolationMode = BitmapInterpolationMode.Fant;
        await encoder.FlushAsync();

        var decoder = await BitmapDecoder.CreateAsync(stream);

        return await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
    }
}
