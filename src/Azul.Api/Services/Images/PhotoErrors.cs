using Azul.Api.Common.Exceptions;

namespace Azul.Api.Services.Images;

// Photo upload errors. All are 400 on the "photo" field; the front shows its own text for each code.
public static class PhotoErrors
{
    public const string Field = "photo";

    public static ValidationFailedException Missing()
        => ValidationFailedException.ForField(Field, "Send the photo in the 'photo' form field.", "photo_missing");

    public static ValidationFailedException TooLarge()
        => ValidationFailedException.ForField(Field, $"The photo cannot exceed {PhotoProcessor.MaxFileBytes / 1024 / 1024} MB.", "photo_too_large");

    public static ValidationFailedException TooManyPixels()
        => ValidationFailedException.ForField(Field, "The photo has too many pixels.", "photo_too_large");

    public static ValidationFailedException InvalidType()
        => ValidationFailedException.ForField(Field, "The photo must be a JPG, PNG or WebP image.", "photo_invalid_type");
}
