using System.Security.Cryptography;

namespace Azul.Api.Common.PublicCodes;

// Short opaque code for public URLs (/prestadores/k7Qx2mPa): it says nothing about the record,
// can't be walked like an int id and never changes.
public static class PublicCodeGenerator
{
    public const int Length = 8;

    // Room to grow the code later without a new migration.
    public const int MaxLength = 12;

    // Without the look-alikes 0 O o 1 l I, so a code read aloud or copied by hand still works.
    public const string Letters = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ";
    public const string Alphabet = Letters + "23456789";

    // 56^7 * 48 (about 5 * 10^13) codes: a clash is practically impossible, and the unique index
    // in the database rejects it anyway.
    public static string New()
    {
        // The first character is always a letter, so a code is never all digits and never
        // collides with the old numeric routes (/api/providers/{id:int}).
        Span<char> code = stackalloc char[Length];
        code[0] = Letters[RandomNumberGenerator.GetInt32(Letters.Length)];
        for (var i = 1; i < Length; i++)
        {
            code[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        return new string(code);
    }
}
