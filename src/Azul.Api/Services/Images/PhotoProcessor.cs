using SkiaSharp;

namespace Azul.Api.Services.Images;

// Turns an uploaded photo into the only size we keep: a 512 px square WebP. Re-encoding drops all metadata
// (GPS, camera data), because only the pixels are written.
public class PhotoProcessor
{
    public const long MaxFileBytes = 5 * 1024 * 1024;
    public const string ContentType = "image/webp";

    // A decoded image takes about 4 bytes per pixel: 40 MP is ~160 MB, which fits in the 512 MB of Cloud Run.
    private const long MaxPixels = 40_000_000;
    private const int Size = 512;
    private const int WebpQuality = 80;
    private static readonly SKEncodedImageFormat[] AllowedFormats =
        [SKEncodedImageFormat.Jpeg, SKEncodedImageFormat.Png, SKEncodedImageFormat.Webp];

    // One photo at a time: two big photos decoded at once could run the API out of memory.
    // The second upload waits for the first one (a few hundred milliseconds).
    private static readonly SemaphoreSlim OneAtATime = new(1, 1);

    public async Task<MemoryStream> ToSquareWebpAsync(Stream input)
    {
        await OneAtATime.WaitAsync();
        try
        {
            return Process(input);
        }
        finally
        {
            OneAtATime.Release();
        }
    }

    private static MemoryStream Process(Stream input)
    {
        // The codec reads only the header: the real format (from the bytes, not the file name) and the size.
        using var codec = SKCodec.Create(input) ?? throw PhotoErrors.InvalidType();
        if (!AllowedFormats.Contains(codec.EncodedFormat))
        {
            throw PhotoErrors.InvalidType();
        }

        if ((long)codec.Info.Width * codec.Info.Height > MaxPixels)
        {
            throw PhotoErrors.TooManyPixels();
        }

        using var decoded = Decode(codec);
        using var square = CropToSquare(decoded, codec.EncodedOrigin);
        using var data = square.Encode(SKEncodedImageFormat.Webp, WebpQuality);

        var output = new MemoryStream();
        data.SaveTo(output);
        output.Position = 0;
        return output;
    }

    // Decodes the pixels, smaller when the format allows it (a JPEG can be decoded at 1/2, 1/4 or 1/8 of its size
    // without reading it whole). The shorter side stays at least 512 px so the crop does not lose quality.
    private static SKBitmap Decode(SKCodec codec)
    {
        var size = codec.Info.Size;
        foreach (var scale in new[] { 0.125f, 0.25f, 0.5f })
        {
            var scaled = codec.GetScaledDimensions(scale);
            if (Math.Min(scaled.Width, scaled.Height) >= Size)
            {
                size = scaled;
                break;
            }
        }

        var info = new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var bitmap = new SKBitmap(info);
        var result = codec.GetPixels(info, bitmap.GetPixels());
        // IncompleteInput: a truncated file that still decoded most of the image; we accept it.
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            bitmap.Dispose();
            throw PhotoErrors.InvalidType();
        }

        return bitmap;
    }

    // Takes the centered square of the photo, scales it to 512 px and turns it the way the camera says (EXIF origin):
    // phones save many photos sideways and only write "rotate me" in the metadata, which we are about to drop.
    private static SKImage CropToSquare(SKBitmap source, SKEncodedOrigin origin)
    {
        var side = Math.Min(source.Width, source.Height);
        var crop = SKRectI.Create((source.Width - side) / 2, (source.Height - side) / 2, side, side);

        using var surface = SKSurface.Create(new SKImageInfo(Size, Size, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);

        // Transformations of a square around its center: they never move it out of the canvas.
        canvas.Translate(Size / 2f, Size / 2f);
        ApplyOrigin(canvas, origin);
        canvas.Translate(-Size / 2f, -Size / 2f);

        using var image = SKImage.FromBitmap(source);
        using var paint = new SKPaint();
        canvas.DrawImage(image, crop, SKRect.Create(Size, Size), new SKSamplingOptions(SKCubicResampler.Mitchell), paint);

        return surface.Snapshot();
    }

    private static void ApplyOrigin(SKCanvas canvas, SKEncodedOrigin origin)
    {
        switch (origin)
        {
            case SKEncodedOrigin.TopRight: // mirrored
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.BottomRight: // upside down
                canvas.RotateDegrees(180);
                break;
            case SKEncodedOrigin.BottomLeft: // mirrored upside down
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.LeftTop: // mirrored and turned
                canvas.Scale(-1, 1);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightTop: // turned left: the usual portrait photo of a phone
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom: // mirrored and turned
                canvas.Scale(1, -1);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.LeftBottom: // turned right
                canvas.RotateDegrees(-90);
                break;
        }
    }
}
