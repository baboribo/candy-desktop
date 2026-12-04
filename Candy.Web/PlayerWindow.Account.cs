using System.Runtime.InteropServices;
using Candy.Online;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Candy.Web;

internal sealed partial class PlayerWindow
{
    private const string signInUrl = "https://accounts.google.com/ServiceLogin?service=youtube&continue=https%3A%2F%2Fmusic.youtube.com%2F";
    private WebView2? accountView;
    private bool interactiveAccount;
    private int accountGeneration;
    private ulong accountNavigation;
    private PlayerAccount accountState = PlayerAccount.Unknown;

    private async Task<bool> HandleAccountCommandAsync(PlayerCommand command)
    {
        switch (command.Action)
        {
            case "account":
                await RefreshAccountAsync();
                return true;
            case "signin":
                await BeginSignInAsync();
                return true;
            case "cancel-signin":
                CloseAccountPanel();
                return true;
            case "signout":
                await SignOutAsync();
                return true;
            default:
                return false;
        }
    }

    private async Task RefreshAccountAsync()
    {
        if (interactiveAccount)
        {
            PublishAccount(accountState, true);
            return;
        }
        int generation = ++accountGeneration;
        // During startup the current track may not have loaded its account configuration yet.
        // In that case check the saved profile on a separate controller while playback continues.
        var available = view.CoreWebView2;
        if (MusicAccountPage.IsMusic(available.Source))
        {
            var account = await MusicAccountPage.ReadAsync(available);
            if (generation != accountGeneration || stopping) return;
            if (account.Status != "unknown")
            {
                PublishAccount(account, true);
                return;
            }
        }

        PublishAccount(PlayerAccount.Unknown, true);
        var surface = await EnsureAccountViewAsync();
        if (generation != accountGeneration || stopping) return;
        surface.CoreWebView2.Navigate(MusicAddress.Home);
    }

    private async Task BeginSignInAsync()
    {
        int generation = ++accountGeneration;
        var surface = await EnsureAccountViewAsync();
        if (generation != accountGeneration || stopping) return;
        interactiveAccount = true;
        surface.Visible = true;
        surface.BringToFront();
        RequestPanel(true);
        surface.Focus();
        surface.CoreWebView2.Navigate(signInUrl);
    }

    private async Task<WebView2> EnsureAccountViewAsync()
    {
        if (accountView != null) return accountView;
        var surface = new WebView2 { Dock = DockStyle.Fill, Visible = false, DefaultBackgroundColor = view.DefaultBackgroundColor };
        Controls.Add(surface);
        try
        {
            // A background account check can run while the entire child form is hidden.
            // WinForms normally defers child HWND creation until first display.
            _ = surface.Handle;
            // Both controllers use Candy's environment and its default persistent profile. Login can
            // proceed on this pane while the independent media controller continues playing.
            await surface.EnsureCoreWebView2Async(view.CoreWebView2.Environment);
            var core = surface.CoreWebView2;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.IsPasswordAutosaveEnabled = false;
            core.NavigationStarting += (_, e) =>
            {
                if (e.Uri != "about:blank" && !Allowed(e.Uri)) { e.Cancel = true; return; }
                accountNavigation = e.NavigationId;
            };
            core.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                if (e.IsUserInitiated && Allowed(e.Uri)) core.Navigate(e.Uri);
            };
            core.DownloadStarting += (_, e) => e.Cancel = true;
            core.LaunchingExternalUriScheme += (_, e) => e.Cancel = true;
            core.NavigationCompleted += async (_, e) =>
            {
                if (stopping || !ReferenceEquals(accountView, surface) || e.NavigationId != accountNavigation) return;
                if (!e.IsSuccess)
                {
                    if (e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled && interactiveAccount)
                        Report("Google 로그인 페이지를 불러오지 못했습니다. 네트워크 연결을 확인하고 다시 시도해 주세요.");
                    return;
                }
                try
                {
                    if (interactiveAccount && SignInRejected(core.Source))
                    {
                        PublishAccount(new("blocked"));
                        Report("Google에서 이 앱의 로그인 요청을 거절했습니다. 계정 화면에서 Google의 안내를 확인해 주세요.");
                        return;
                    }
                    if (MusicAccountPage.IsMusic(core.Source))
                        await ReadLoadedAccountAsync(surface, e.NavigationId, accountGeneration);
                }
                catch (Exception ex) when (ex is COMException or InvalidOperationException or OperationCanceledException) { }
            };
            accountView = surface;
            return surface;
        }
        catch
        {
            surface.Dispose();
            throw;
        }
    }

    private static bool SignInRejected(string source)
    {
        if (!Uri.TryCreate(source, UriKind.Absolute, out var uri) || uri is not { Scheme: "https", Host: "accounts.google.com" }) return false;
        return uri.AbsolutePath.Split('/').Contains("rejected", StringComparer.OrdinalIgnoreCase)
            || string.Equals(System.Web.HttpUtility.ParseQueryString(uri.Query)["error"], "disallowed_useragent", StringComparison.OrdinalIgnoreCase);
    }

    private async Task ReadLoadedAccountAsync(WebView2 surface, ulong navigationId, int generation)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            if (stopping || generation != accountGeneration || navigationId != accountNavigation || surface.IsDisposed) return;
            var account = await MusicAccountPage.ReadAsync(surface.CoreWebView2);
            if (stopping || generation != accountGeneration || navigationId != accountNavigation) return;
            if (account.Status != "unknown")
            {
                PublishAccount(account, true);
                if (interactiveAccount && account.Status == "signed-in")
                {
                    CancelLikedSongsRequest();
                    CloseAccountPanel();
                    ReloadForAccountChange();
                }
                return;
            }
            await Task.Delay(500, closing.Token);
        }
        if (!stopping && generation == accountGeneration && navigationId == accountNavigation) PublishAccount(PlayerAccount.Unknown, true);
    }

    private async Task SignOutAsync()
    {
        CloseAccountPanel();
        ++accountGeneration;
        CancelLikedSongsRequest();
        DisposeAccount();
        var core = view.CoreWebView2;
        await core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.Cookies | CoreWebView2BrowsingDataKinds.AllDomStorage);
        if (stopping) return;
        PublishAccount(PlayerAccount.Guest, true);
        ReloadForAccountChange();
    }

    private void PublishAccount(PlayerAccount newState, bool force = false)
    {
        if (!force && newState == accountState) return;
        if (newState != accountState && accountState.Status == "signed-in") CancelLikedSongsRequest();
        accountState = newState;
        outgoing.Writer.TryWrite(new("account", Account: newState));
    }

    private void CloseAccountPanel()
    {
        if (!interactiveAccount) return;
        // Return native keyboard focus while the account document still owns its HWND.
        RequestPanel(false);
        interactiveAccount = false;
        ++accountGeneration;
        if (accountView != null)
        {
            accountView.Visible = false;
            // Do not retain an abandoned page containing account inputs in memory.
            if (!MusicAccountPage.IsMusic(accountView.CoreWebView2.Source)) DisposeAccount();
        }
        view.BringToFront();
    }

    private void DisposeAccount()
    {
        var old = accountView;
        accountView = null;
        old?.Dispose();
    }
}
