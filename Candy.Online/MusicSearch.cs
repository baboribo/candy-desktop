using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Candy.Online;

public sealed record OnlineSong(string VideoId, string Title, string Artist, string Duration, string ThumbnailUrl);

public sealed class MusicSearch
{
    private static readonly HttpClient sharedClient = new() { Timeout = TimeSpan.FromSeconds(15) };
    private const string apiRoot = "https://youtubei.googleapis.com/youtubei/v1/";
    public const int PlaylistLimit = 200;
    private static readonly Regex playlistPattern = new(@"\A[A-Za-z0-9_-]{2,128}\z", RegexOptions.CultureInvariant);
    private const string songsFilter = "EgWKAQIIAWoMEA4QChADEAQQCRAF";
    private static readonly Regex idPattern = new(@"\A[A-Za-z0-9_-]{11}\z", RegexOptions.CultureInvariant);
    private static readonly Regex durationPattern = new(@"\A[0-9]{1,3}:[0-5][0-9](?::[0-5][0-9])?\z", RegexOptions.CultureInvariant);
    private readonly HttpClient client;

    public MusicSearch(HttpClient? client = null) => this.client = client ?? sharedClient;

    public async Task<IReadOnlyList<OnlineSong>> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(query))
            return Array.Empty<OnlineSong>();
        if (TryParseUrl(query, out var direct))
            return new[] { direct };

        using var json = await RequestAsync("search", new { context = Context(), query = query.Trim(), @params = songsFilter }, cancellationToken)
            .ConfigureAwait(false);
        var contents = Property(json.RootElement, "contents");
        if (contents.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("YouTube Music returned an unrecognised search response.");

        var songs = new List<OnlineSong>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in Rows(contents))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var song = ReadSong(row);
            if (song is not null && seen.Add(song.VideoId))
                songs.Add(song);
        }
        return songs;
    }

    private static object Context() => new
    {
        client = new
        {
            clientName = "WEB_REMIX",
            clientVersion = "1." + DateTime.UtcNow.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".01.00",
            hl = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName is "iv" or "" ? "en" : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName
        },
        user = new { }
    };

    private async Task<JsonDocument> RequestAsync(string endpoint, object payload, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, apiRoot + endpoint + "?prettyPrint=false")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.TryAddWithoutValidation("Origin", "https://music.youtube.com");
        using var response = await client.SendAsync(request, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        return await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);
    }

    public static bool TryParsePlaylistUrl(string value, [NotNullWhen(true)] out string? playlistId)
    {
        playlistId = null;
        if (!TryYouTubeUri(value, out var uri) || uri.IdnHost.Equals("youtu.be", StringComparison.OrdinalIgnoreCase))
            return false;

        var path = uri.AbsolutePath.TrimEnd('/');
        string? id = null;
        if (path == "/playlist")
            id = QueryValue(uri, "list");
        else if (path.StartsWith("/browse/MPRE", StringComparison.Ordinal))
            id = path["/browse/".Length..];

        if (id is null || !playlistPattern.IsMatch(id))
            return false;
        playlistId = id;
        return true;
    }

    /// <summary>Returns the first 200 available entries, preserving playlist order and repeats.</summary>
    public async Task<IReadOnlyList<OnlineSong>> GetPlaylistAsync(string playlistId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (playlistId is null || !playlistPattern.IsMatch(playlistId))
            throw new ArgumentException("Invalid YouTube playlist identifier.", nameof(playlistId));

        bool album = playlistId.StartsWith("MPRE", StringComparison.Ordinal);
        string browseId = album ? playlistId : "VL" + playlistId;
        using var firstPage = await RequestAsync("browse", new { context = Context(), browseId }, cancellationToken).ConfigureAwait(false);
        var shelf = NamedChildren(Property(firstPage.RootElement, "contents"), album ? "musicShelfRenderer" : "musicPlaylistShelfRenderer").FirstOrDefault();
        if (shelf.ValueKind == JsonValueKind.Undefined)
            throw new InvalidDataException("YouTube Music could not open this playlist or album.");

        var albumHeader = album ? NamedChildren(Property(firstPage.RootElement, "contents"), "musicResponsiveHeaderRenderer").FirstOrDefault() : default;
        var albumArtist = string.Concat(Items(Path(albumHeader, "straplineTextOne", "runs")).Select(run => StringValue(Property(run, "text")))).Trim();
        var albumArtwork = Thumbnail(albumHeader);

        var songs = new List<OnlineSong>();
        var receivedTokens = new HashSet<string>(StringComparer.Ordinal);
        string? continuation = AppendPage(shelf, songs, albumArtist, albumArtwork, cancellationToken);
        while (songs.Count < PlaylistLimit && continuation is not null)
        {
            if (receivedTokens.Count >= 100)
                throw new InvalidDataException("YouTube Music returned too many unavailable playlist pages.");
            if (!receivedTokens.Add(continuation))
                throw new InvalidDataException("YouTube Music returned the same playlist page twice.");

            using var page = await RequestAsync("browse", new { context = Context(), continuation }, cancellationToken).ConfigureAwait(false);
            var next = NamedChildren(page.RootElement, "appendContinuationItemsAction").FirstOrDefault();
            if (next.ValueKind == JsonValueKind.Undefined)
                next = Path(page.RootElement, "continuationContents", "musicPlaylistShelfContinuation");
            if (next.ValueKind == JsonValueKind.Undefined)
                throw new InvalidDataException("YouTube Music could not load the next playlist page.");
            continuation = AppendPage(next, songs, albumArtist, albumArtwork, cancellationToken);
        }
        return songs;
    }

    private static string? AppendPage(JsonElement shelf, List<OnlineSong> songs, string fallbackArtist, string fallbackArtwork, CancellationToken token)
    {
        var items = Property(shelf, "contents");
        if (items.ValueKind != JsonValueKind.Array)
            items = Property(shelf, "continuationItems");
        if (items.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("YouTube Music returned an unrecognised playlist response.");

        foreach (var row in Rows(items))
        {
            token.ThrowIfCancellationRequested();
            var song = ReadSong(row);
            if (song is not null)
                songs.Add(song with
                {
                    Artist = song.Artist.Length == 0 ? fallbackArtist : song.Artist,
                    ThumbnailUrl = song.ThumbnailUrl.Length == 0 ? fallbackArtwork : song.ThumbnailUrl
                });
            if (songs.Count == PlaylistLimit)
                return null;
        }
        foreach (var item in Items(items))
        {
            var continuation = StringValue(Path(item, "continuationItemRenderer", "continuationEndpoint", "continuationCommand", "token"));
            if (!string.IsNullOrEmpty(continuation))
                return continuation;
        }
        foreach (var item in Items(Property(shelf, "continuations")))
        {
            var continuation = StringValue(Path(item, "nextContinuationData", "continuation"));
            if (!string.IsNullOrEmpty(continuation))
                return continuation;
        }
        return null;
    }

    private static bool TryYouTubeUri(string value, [NotNullWhen(true)] out Uri? uri) =>
        Uri.TryCreate(value?.Trim(), UriKind.Absolute, out uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
        uri.IdnHost.ToLowerInvariant() is "music.youtube.com" or "www.youtube.com" or "youtube.com" or "m.youtube.com" or "youtu.be";

    private static string? QueryValue(Uri uri, string name)
    {
        foreach (var pair in uri.Query.TrimStart('?').Split('&'))
        {
            if (pair.StartsWith(name + "=", StringComparison.Ordinal))
                return Uri.UnescapeDataString(pair[(name.Length + 1)..]);
        }
        return null;
    }

    public static bool TryParseUrl(string value, [NotNullWhen(true)] out OnlineSong? song)
    {
        song = null;
        if (!TryYouTubeUri(value, out var uri))
            return false;

        string? videoId = null;
        var path = uri.AbsolutePath.TrimEnd('/');
        if (uri.IdnHost.Equals("youtu.be", StringComparison.OrdinalIgnoreCase))
            videoId = path.TrimStart('/');
        else if (path == "/watch")
            videoId = QueryValue(uri, "v");
        else if (path.StartsWith("/shorts/", StringComparison.Ordinal) || path.StartsWith("/live/", StringComparison.Ordinal))
            videoId = path[(path.IndexOf('/', 1) + 1)..];
        if (videoId is null || !idPattern.IsMatch(videoId))
            return false;
        song = new OnlineSong(videoId, videoId, "YouTube Music", "", $"https://i.ytimg.com/vi/{videoId}/hqdefault.jpg");
        return true;
    }

    private static OnlineSong? ReadSong(JsonElement row)
    {
        if (StringValue(Property(row, "musicItemRendererDisplayPolicy")) == "MUSIC_ITEM_RENDERER_DISPLAY_POLICY_GREY_OUT")
            return null;

        var columns = Items(Property(row, "flexColumns"))
            .Select(c => Items(Path(c, "musicResponsiveListItemFlexColumnRenderer", "text", "runs")).ToArray())
            .ToArray();
        var titleRuns = columns.FirstOrDefault();
        if (titleRuns is null || titleRuns.Length == 0)
            return null;

        var id = StringValue(Path(row, "playlistItemData", "videoId")) ??
                 StringValue(Path(titleRuns[0], "navigationEndpoint", "watchEndpoint", "videoId")) ??
                 StringValue(Path(row, "overlay", "musicItemThumbnailOverlayRenderer", "content", "musicPlayButtonRenderer", "playNavigationEndpoint", "watchEndpoint", "videoId"));
        var title = string.Concat(titleRuns.Select(run => StringValue(Property(run, "text")))).Trim();
        if (id is null || !idPattern.IsMatch(id) || title.Length == 0)
            return null;

        var details = columns.Skip(1).SelectMany(column => column).ToArray();
        var artists = details.Where(IsArtistRun)
            .Select(run => StringValue(Property(run, "text"))).Where(text => !string.IsNullOrWhiteSpace(text)).Distinct();
        var artist = string.Join(", ", artists);
        if (artist.Length == 0 && columns.Length > 1)
            artist = StringValue(Property(columns[1].FirstOrDefault(), "text")) ?? "";

        var fixedRuns = Items(Property(row, "fixedColumns"))
            .SelectMany(c => Items(Path(c, "musicResponsiveListItemFixedColumnRenderer", "text", "runs")));
        var duration = details.Concat(fixedRuns).Select(run => StringValue(Property(run, "text"))?.Trim())
            .FirstOrDefault(text => text is not null && durationPattern.IsMatch(text));
        return new OnlineSong(id, title, artist, duration ?? "", Thumbnail(row));
    }

    private static string Thumbnail(JsonElement renderer) =>
        Items(Path(renderer, "thumbnail", "musicThumbnailRenderer", "thumbnail", "thumbnails"))
            .Select(t => StringValue(Property(t, "url")))
            .LastOrDefault(url => Uri.TryCreate(url, UriKind.Absolute, out var thumb) && thumb.Scheme == Uri.UriSchemeHttps) ?? "";

    private static bool IsArtistRun(JsonElement run)
    {
        var browse = Path(run, "navigationEndpoint", "browseEndpoint");
        var pageType = StringValue(Path(browse, "browseEndpointContextSupportedConfigs", "browseEndpointContextMusicConfig", "pageType"));
        return pageType == "MUSIC_PAGE_TYPE_ARTIST" || (StringValue(Property(browse, "browseId"))?.StartsWith("UC", StringComparison.Ordinal) == true);
    }

    private static IEnumerable<JsonElement> Rows(JsonElement element) =>
        NamedChildren(element, "musicResponsiveListItemRenderer");

    private static IEnumerable<JsonElement> NamedChildren(JsonElement element, string key)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty(key, out var row))
            {
                yield return row;
                yield break;
            }
            foreach (var property in element.EnumerateObject())
                foreach (var childRow in NamedChildren(property.Value, key))
                    yield return childRow;
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray())
                foreach (var childRow in NamedChildren(child, key))
                    yield return childRow;
        }
    }

    private static JsonElement Property(JsonElement node, string key) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(key, out var value) ? value : default;

    private static JsonElement Path(JsonElement node, params string[] keys)
    {
        foreach (string key in keys)
            node = Property(node, key);
        return node;
    }

    private static IEnumerable<JsonElement> Items(JsonElement node) =>
        node.ValueKind == JsonValueKind.Array ? node.EnumerateArray() : Enumerable.Empty<JsonElement>();

    private static string? StringValue(JsonElement node) => node.ValueKind == JsonValueKind.String ? node.GetString() : null;
}
