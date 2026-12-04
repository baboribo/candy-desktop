using System.Runtime.InteropServices;
using System.Text.Json;
using Candy.Online;
using Microsoft.Web.WebView2.Core;

namespace Candy.Web;

internal static class MusicAccountPage
{
    // Read only the signed-in flag and a public channel handle, and only on YouTube Music.
    // Google account pages, form inputs and the WebView cookie store stay outside this script.
    private const string readAccount = """
        (() => {
          if (window !== window.top || location.origin !== 'https://music.youtube.com') return null;
          const value = window.ytcfg?.get?.('LOGGED_IN');
          if (typeof value !== 'boolean') return null;
          const handle = document.querySelector('ytmusic-active-account-header-renderer #channel-handle')?.textContent?.trim();
          return { status: value ? 'signed-in' : 'guest',
                   displayName: value && handle?.startsWith('@') ? handle.slice(0, 90) : null };
        })()
        """;

    public static bool IsMusic(string source) => Uri.TryCreate(source, UriKind.Absolute, out var page)
        && page is { Scheme: "https", Host: "music.youtube.com", IsDefaultPort: true, UserInfo.Length: 0 };

    public static async Task<PlayerAccount> ReadAsync(CoreWebView2 core)
    {
        var unknown = new PlayerAccount("unknown");
        try
        {
            if (!IsMusic(core.Source)) return unknown;
            var raw = await core.ExecuteScriptAsync(readAccount);
            if (!IsMusic(core.Source)) return unknown;
            var account = JsonSerializer.Deserialize<PlayerAccount>(raw, PlayerProtocol.Json);
            return account?.Status is "signed-in" or "guest" ? account : unknown;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or JsonException) { return unknown; }
    }
}
