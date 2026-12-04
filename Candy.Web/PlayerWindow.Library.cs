using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Candy.Online;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Candy.Web;

internal sealed partial class PlayerWindow
{
    private const string likedSongsAddress = "https://music.youtube.com/playlist?list=LM";
    private CancellationTokenSource? likedSongsRequest;

    private void StartLikedSongsRequest(string? requestId)
    {
        if (string.IsNullOrEmpty(requestId) || requestId.Length > 64 || stopping) return;
        CancelLikedSongsRequest();
        var request = CancellationTokenSource.CreateLinkedTokenSource(closing.Token);
        likedSongsRequest = request;
        _ = ReadLikedSongsAsync(requestId, request);
    }

    private void CancelLikedSongsRequest()
    {
        var request = likedSongsRequest;
        likedSongsRequest = null;
        request?.Cancel();
    }

    private async Task ReadLikedSongsAsync(string requestId, CancellationTokenSource request)
    {
        LikedSongsResult result = new(requestId, "unavailable", []);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(request.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(35));
            result = await LoadLikedSongsPageAsync(requestId, timeout.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is InvalidOperationException or COMException or JsonException or IOException or UnauthorizedAccessException) { }
        finally
        {
            if (ReferenceEquals(likedSongsRequest, request))
            {
                likedSongsRequest = null;
                if (!closing.IsCancellationRequested)
                    outgoing.Writer.TryWrite(new PlayerMessage("liked-songs", Library: result));
            }
            request.Dispose();
        }
    }

    private async Task<LikedSongsResult> LoadLikedSongsPageAsync(string requestId, CancellationToken token)
    {
        // A second controller reads the signed-in profile's playlist document. The playback
        // controller keeps its own page, media element, focus and position throughout.
        using var library = new WebView2 { Visible = false, TabStop = false, Size = new Size(960, 720) };
        Controls.Add(library);
        _ = library.Handle;
        var active = view.CoreWebView2;
        var environment = active.Environment;
        var options = environment.CreateCoreWebView2ControllerOptions();
        options.ProfileName = active.Profile.ProfileName;
        options.IsInPrivateModeEnabled = active.Profile.IsInPrivateModeEnabled;
        await library.EnsureCoreWebView2Async(environment, options).WaitAsync(token);
        var core = library.CoreWebView2;
        core.IsMuted = true;
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.IsWebMessageEnabled = false;
        core.NewWindowRequested += (_, e) => e.Handled = true;
        core.PermissionRequested += (_, e) =>
        {
            e.SavesInProfile = false;
            e.State = CoreWebView2PermissionState.Deny;
        };
        string? terminal = null;
        bool documentReady = false;
        core.NavigationStarting += (_, e) =>
        {
            documentReady = false;
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.IsDefaultPort)
            {
                if (uri.Host == "music.youtube.com" && uri.AbsolutePath is "/playlist" or "/browse/VLLM") return;
                if (uri.Host is "accounts.google.com" or "accounts.youtube.com") terminal = "guest";
            }
            terminal ??= "unavailable";
            e.Cancel = true;
        };
        core.DOMContentLoaded += (_, _) => documentReady = true;
        core.NavigationCompleted += (_, e) =>
        {
            if (!e.IsSuccess || e.HttpStatusCode >= 400) terminal ??= "unavailable";
        };
        core.Navigate(likedSongsAddress);
        var songs = new Dictionary<string, OnlineSong>(StringComparer.Ordinal);
        var waiting = Stopwatch.StartNew();
        bool fullPageSeen = false;
        while (!token.IsCancellationRequested)
        {
            if (terminal is not null) return new(requestId, terminal, []);
            if (documentReady)
            {
                var identity = await MusicAccountPage.ReadAsync(core).WaitAsync(token);
                if (identity.Status == "guest") return new(requestId, "guest", []);
                if (identity.IsSignedIn)
                {
                    string json = await core.ExecuteScriptAsync(LikedSongsPage.Read).WaitAsync(token);
                    var page = JsonSerializer.Deserialize<LikedSongsPageData>(json, PlayerProtocol.Json);
                    if (page is not null)
                    {
                        if (page.Empty && songs.Count == 0) return new(requestId, "ready", []);
                        int previousCount = songs.Count;
                        foreach (var song in page.Songs)
                            if (PlayerProtocol.IsVideoId(song.VideoId) && !string.IsNullOrWhiteSpace(song.Title))
                                songs.TryAdd(song.VideoId, song);
                        if (songs.Count != previousCount) waiting.Restart();
                        bool hasAll = !page.More && songs.Count > 0;
                        if (songs.Count > MusicSearch.PlaylistLimit ||
                            songs.Count >= MusicSearch.PlaylistLimit && page.More ||
                            hasAll && fullPageSeen ||
                            songs.Count > 0 && waiting.Elapsed >= TimeSpan.FromSeconds(5))
                            return new(requestId, "ready", songs.Values.Take(MusicSearch.PlaylistLimit).ToArray(),
                                page.More || songs.Count > MusicSearch.PlaylistLimit);
                        fullPageSeen = hasAll;
                    }
                }
            }
            await Task.Delay(450, token);
        }
        token.ThrowIfCancellationRequested();
        return new(requestId, "unavailable", []);
    }

    private sealed record LikedSongsPageData(OnlineSong[] Songs, bool More, bool Empty);
}
