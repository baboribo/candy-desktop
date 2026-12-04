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
}
