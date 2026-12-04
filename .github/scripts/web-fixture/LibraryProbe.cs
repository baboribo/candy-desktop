using System.Reflection;
using System.Text.Json;
using Candy.Online;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

// Check the published library parser on an isolated same-profile document, while the
// fixture's playback page stays on its original song. All HTML is local to the test run.
internal static class LibraryProbe
{
    public static async Task VerifyAsync(WebView2 playback, CancellationToken token)
    {
        const string origin = "https://music.youtube.com";
        var assembly = Assembly.Load("Candy.Web");
        var script = (string)assembly.GetType("Candy.Web.LikedSongsPage", true)!
            .GetField("Read", BindingFlags.Static | BindingFlags.Public)!.GetRawConstantValue()!;
        var readAccount = assembly.GetType("Candy.Web.MusicAccountPage", true)!.GetMethod("ReadAsync")!;
        string? originalPage = playback.CoreWebView2.Source;
        string directory = Directory.CreateTempSubdirectory("CandyLibraryFixture-").FullName;
        try
        {
            await File.WriteAllTextAsync(Path.Combine(directory, "library.html"), """
                <!DOCTYPE html><meta charset="utf-8">
                <ytmusic-browse-response><ytmusic-playlist-shelf-renderer>
                <ytmusic-responsive-list-item-renderer>
                <div class="title-column"><a href="/watch?v=CandyTest01">테스트 음악</a></div>
                <div class="secondary-flex-columns"><span class="flex-column">Test Artist</span></div>
                <div class="fixed-columns"><span class="fixed-column">3:17</span></div>
                </ytmusic-responsive-list-item-renderer>
                </ytmusic-playlist-shelf-renderer>
                <ytmusic-responsive-list-item-renderer><a href="/watch?v=CandyTest02">Suggestion</a></ytmusic-responsive-list-item-renderer>
                </ytmusic-browse-response>
                <script>
                  history.replaceState(null, '', '/playlist?list=LM');
                  window.ytcfg = {get: key => key === 'LOGGED_IN' ? true : undefined};
                </script>
                """, token);
            using var browser = new WebView2 { Visible = false, Size = new Size(640, 360) };
            playback.FindForm()!.Controls.Add(browser);
            _ = browser.Handle;
            var active = playback.CoreWebView2;
            var environment = active.Environment;
            var options = environment.CreateCoreWebView2ControllerOptions();
            options.ProfileName = active.Profile.ProfileName;
            options.IsInPrivateModeEnabled = active.Profile.IsInPrivateModeEnabled;
            await browser.EnsureCoreWebView2Async(environment, options).WaitAsync(token);
            var core = browser.CoreWebView2;
            core.SetVirtualHostNameToFolderMapping("music.youtube.com", directory, CoreWebView2HostResourceAccessKind.Deny);
            var loaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            core.DOMContentLoaded += (_, _) => loaded.TrySetResult();
            core.Navigate(origin + "/library.html");
            await loaded.Task.WaitAsync(token);
            var identity = await ((Task<PlayerAccount>)readAccount.Invoke(null, [core])!).WaitAsync(token);
            using var result = JsonDocument.Parse(await core.ExecuteScriptAsync(script).WaitAsync(token));
            var rows = result.RootElement.GetProperty("songs").Deserialize<OnlineSong[]>(PlayerProtocol.Json);
            if (!identity.IsSignedIn || rows is not [{ VideoId: "CandyTest01", Title: "테스트 음악", Artist: "Test Artist", Duration: "3:17" }])
                throw new InvalidOperationException("The signed-in playlist fixture returned unexpected tracks.");
            if (playback.CoreWebView2.Source != originalPage) throw new InvalidOperationException("Loading the library navigated playback.");
        }
        finally
        {
            try { Directory.Delete(directory, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
