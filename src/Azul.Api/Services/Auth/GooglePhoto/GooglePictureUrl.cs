using System.Text.RegularExpressions;

namespace Azul.Api.Services.Auth.GooglePhoto;

// The Google account picture URL, checked and asked for at 512 px. Only https on Google's picture hosts
// (*.googleusercontent.com): the URL comes from the ID token, but it is still fetched by the server.
public static partial class GooglePictureUrl
{
    public const int Size = 512;
    private const string AllowedHostSuffix = ".googleusercontent.com";

    // Google takes the size from the options after the last "=" ("...=s96-c"): they are replaced.
    [GeneratedRegex("=[^/=]*$")]
    private static partial Regex SizeOptions();

    public static Uri? ToFetch(string? pictureUrl)
    {
        if (!Uri.TryCreate(pictureUrl, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !uri.IsDefaultPort
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !uri.Host.EndsWith(AllowedHostSuffix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var builder = new UriBuilder(uri) { Query = "", Fragment = "" };
        var path = builder.Path;
        var sized = $"=s{Size}-c";
        builder.Path = SizeOptions().IsMatch(path) ? SizeOptions().Replace(path, sized) : path + sized;
        return builder.Uri;
    }
}
