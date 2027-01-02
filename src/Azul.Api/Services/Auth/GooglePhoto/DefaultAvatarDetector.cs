using SkiaSharp;

namespace Azul.Api.Services.Auth.GooglePhoto;

// Tells Google's default picture from anything else. The default one is a single flat color with a white initial
// in the middle: the whole border is that color, and every pixel is that color, white, or a blend of the two (the
// letter's antialiasing). Anything with another color (a photo, an illustration, a logo in other colors) or drawn
// up to the edges is offered.
public static class DefaultAvatarDetector
{
    // Small enough to be quick, big enough to see the letter.
    private const int SampleSize = 64;
    // The outer band that must be background: the initial never gets this close to the edge.
    private const int BorderWidth = 6;
    // How far a channel may be from the expected color (JPEG noise).
    private const int Tolerance = 28;
    // A flat light background cannot be told from a white letter: it is not Google's default.
    private const int LightestBackground = 215;
    // Share of the border that must be background, and of the image that must be background, letter or blend.
    private const double BorderShare = 0.98;
    private const double FitShare = 0.97;
    // The letter: white pixels between these shares of the image.
    private const double MinLetterShare = 0.02;
    private const double MaxLetterShare = 0.4;

    public static bool LooksLikeDefault(SKBitmap picture)
    {
        using var sample = picture.Resize(
            new SKImageInfo(SampleSize, SampleSize, SKColorType.Rgba8888, SKAlphaType.Premul),
            new SKSamplingOptions(SKFilterMode.Linear));
        if (sample is null)
        {
            return true;
        }

        var background = BorderColor(sample);
        if (Math.Min(background.Red, Math.Min(background.Green, background.Blue)) > LightestBackground)
        {
            return false;
        }

        int border = 0, borderBackground = 0, fit = 0, letter = 0;
        for (var y = 0; y < SampleSize; y++)
        {
            for (var x = 0; x < SampleSize; x++)
            {
                var color = sample.GetPixel(x, y);
                var share = WhiteShare(color, background, out var onLine);
                if (IsBorder(x, y))
                {
                    border++;
                    if (onLine && share < 0.15)
                    {
                        borderBackground++;
                    }
                }
                if (onLine)
                {
                    fit++;
                    if (share > 0.85)
                    {
                        letter++;
                    }
                }
            }
        }

        const int total = SampleSize * SampleSize;
        return borderBackground >= BorderShare * border
               && fit >= FitShare * total
               && letter >= MinLetterShare * total
               && letter <= MaxLetterShare * total;
    }

    private static bool IsBorder(int x, int y) =>
        x < BorderWidth || y < BorderWidth || x >= SampleSize - BorderWidth || y >= SampleSize - BorderWidth;

    // The most common coarse color of the border.
    private static SKColor BorderColor(SKBitmap sample)
    {
        var groups = new Dictionary<int, (int Count, int R, int G, int B)>();
        for (var y = 0; y < SampleSize; y++)
        {
            for (var x = 0; x < SampleSize; x++)
            {
                if (!IsBorder(x, y))
                {
                    continue;
                }
                var c = sample.GetPixel(x, y);
                var key = (c.Red / 32 << 16) | (c.Green / 32 << 8) | c.Blue / 32;
                var g = groups.GetValueOrDefault(key);
                groups[key] = (g.Count + 1, g.R + c.Red, g.G + c.Green, g.B + c.Blue);
            }
        }
        var top = groups.Values.MaxBy(g => g.Count);
        return new SKColor((byte)(top.R / top.Count), (byte)(top.G / top.Count), (byte)(top.B / top.Count));
    }

    // Where the color sits between the background (0) and white (1), and whether it is on that line at all.
    private static double WhiteShare(SKColor color, SKColor background, out bool onLine)
    {
        int[] c = [color.Red, color.Green, color.Blue];
        int[] b = [background.Red, background.Green, background.Blue];
        // The channel with the most room to white gives the steadiest estimate.
        var channel = Enumerable.Range(0, 3).MaxBy(i => 255 - b[i]);
        var share = Math.Clamp((c[channel] - b[channel]) / (double)(255 - b[channel]), 0, 1);
        onLine = Enumerable.Range(0, 3).All(i => Math.Abs(c[i] - (b[i] + share * (255 - b[i]))) <= Tolerance);
        return share;
    }
}
