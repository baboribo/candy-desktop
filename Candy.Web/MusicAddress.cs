using System.Web;
using Candy.Online;

namespace Candy.Web;

internal static class MusicAddress
{
    public const string Home = "https://music.youtube.com";

    public static string Watch(string id) => PlayerProtocol.IsVideoId(id)
        ? $"{Home}/watch?v={id}" : Home;

    public static string FromSearch(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return Home;
        if (MusicSearch.TryParsePlaylistUrl(query, out var list))
            return list.StartsWith("MPRE", StringComparison.Ordinal) ? $"{Home}/browse/{list}" : $"{Home}/playlist?list={list}";
        if (MusicSearch.TryParseUrl(query, out var song)) return Watch(song.VideoId);
        return $"{Home}/search?q={Uri.EscapeDataString(query.Trim())}";
    }

    // Build a fresh public address. Cookies, sign-in URLs, fragments and unrelated query parameters
    // stay inside the WebView profile even if the page redirected during sign-in.
    public static string? PublicPage(Uri? source)
    {
        if (source is not { IsAbsoluteUri: true, Scheme: "https", Host: "music.youtube.com", IsDefaultPort: true }
            || source.UserInfo.Length != 0) return null;
        string path = source.AbsolutePath.TrimEnd('/');
        if (path == "") return Home;
        if (MusicSearch.TryParseUrl(source.AbsoluteUri, out var song)) return Watch(song.VideoId);
        if (MusicSearch.TryParsePlaylistUrl(source.AbsoluteUri, out var list))
            return path == "/playlist" ? $"{Home}/playlist?list={list}" : $"{Home}/browse/{list}";
        if (path != "/search") return null;
        string? terms = HttpUtility.ParseQueryString(source.Query)["q"]?.Trim();
        if (string.IsNullOrWhiteSpace(terms) || Uri.TryCreate(terms, UriKind.Absolute, out _)) return Home;
        return $"{Home}/search?q={Uri.EscapeDataString(terms)}";
    }
}
