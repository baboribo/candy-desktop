using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Candy.Desktop.Logic;

internal static class LyricsClient
{
    private const string defaultUrl = "https://yeugfwqebsgpgbovcxfr.supabase.co";
    private static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 4 * 1024 * 1024 };

    // Read-only. Always check the server again on reopening so artist/AI blocks take effect.
    public static async Task<(LyricsDocument? Document, string Message)> Get(string videoId, CancellationToken token)
    {
        string file = Path.Combine(AppContext.BaseDirectory, "candy-server.json");
        string baseUrl = defaultUrl, key = "";
        if (File.Exists(file))
        {
            using var config = JsonDocument.Parse(await File.ReadAllTextAsync(file, token).ConfigureAwait(false));
            baseUrl = LyricsDocument.Text(config.RootElement,"url") is { Length: > 0 } url ? url : defaultUrl;
            key = LyricsDocument.Text(config.RootElement,"publishableKey");
        }
        key = Environment.GetEnvironmentVariable("CANDY_SUPABASE_PUBLISHABLE_KEY")?.Trim() is { Length: > 0 } env ? env : key.Trim();
        if (key.Length == 0) return (null, "Candy 가사 서버 키를 설정해 주세요. 설치 폴더의 candy-server.json에서 연결할 수 있습니다.");
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var server) || server.Scheme != Uri.UriSchemeHttps || server.UserInfo.Length != 0)
            return (null, "candy-server.json의 서버 HTTPS 주소를 확인해 주세요.");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(server,"/functions/v1/lyrics-song")) {
            Content = JsonContent.Create(new { video_id = videoId })
        };
        request.Headers.Add("apikey", key);
        using var response = await http.SendAsync(request, token).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            using var error = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
            if (LyricsDocument.Text(error.RootElement,"code") == "lyrics_blocked")
                return (null, "이 곡의 Candy 가사는 제공되지 않습니다.");
            if (LyricsDocument.Text(error.RootElement,"error") == "no song for this video")
                return (null, "아직 이 영상에 연결된 Candy 가사가 없습니다.");
        }
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return (null, "서버 연결 키가 승인되지 않았습니다. candy-server.json의 공개 키를 확인해 주세요.");
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        var doc = LyricsDocument.Parse(json.RootElement, videoId);
        return doc.Lines.Count > 0 ? (doc, "") : (null, "이 곡에는 등록된 가사 줄이 없습니다.");
    }
}
