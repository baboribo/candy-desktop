using System.Globalization;
using System.Runtime.InteropServices;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Candy.Online;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Candy.Web;

internal sealed partial class PlayerWindow : Form
{
    private readonly WebView2 view = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(31, 27, 34) };
    private readonly nint parentWindow;
    private readonly NamedPipeClientStream pipe;
    private readonly CancellationTokenSource closing = new();
    private readonly Channel<PlayerMessage> outgoing = Channel.CreateUnbounded<PlayerMessage>(
        new UnboundedChannelOptions { SingleReader = true, AllowSynchronousContinuations = false });
    private readonly System.Windows.Forms.Timer clock = new() { Interval = 500 };
    private string selectedId = "";
    private string? pendingTransport;
    private bool applyVolume;
    private double volume = 1;
    private bool reading;
    private int navigation;
    private ulong navigationId;
    private bool loadingPage;
    private string navigationPhase = "Pending";
    private int httpStatus;
    private bool awaitingStart;
    private string? completedId;
    private PlayerSnapshot? lastState;
    private string? lastError;
    private DateTime waitingSince;
    private bool stopping;
    private double? pendingSeek;
    private bool mediaOnly;
    private bool? documentMediaOnly;
    private const string playerScripts = PlayerPage.Install + ";\n" + PlayerMediaSurface.Install;

    public PlayerWindow(string pipeName, nint parentWindow)
    {
        if (!PlayerSurfaceHost.IsValidParent(parentWindow))
            throw new ArgumentException("A live Candy desktop window is required.", nameof(parentWindow));
        this.parentWindow = parentWindow;
        PlayerSurfaceHost.ClipChildWindows(parentWindow);
        TopLevel = false;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        // WinForms starts the message loop by showing the main form once. This child starts
        // beyond the clipped client area and is hidden in OnShown before the player handshake.
        Bounds = new Rectangle(-20000, -20000, 800, 600);
        Text = "Candy · YouTube Music";
        BackColor = view.DefaultBackgroundColor;
        Controls.Add(view);
        _ = Handle; // A non-top-level Form has a native, rather than managed, parent here.
        pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        clock.Tick += async (_, _) => await PollAsync();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            if (parentWindow != 0) PlayerSurfaceHost.Attach(parameters, parentWindow);
            return parameters;
        }
    }

    protected override void OnShown(EventArgs e)
    {
        HideSurface();
        base.OnShown(e);
        _ = RunAsync();
    }

    private void HideSurface()
    {
        if (!Visible) return;
        PlayerSurfaceHost.RestoreParentFocus(parentWindow, Handle);
        Hide();
    }

    private async Task ApplyViewportAsync(PlayerViewport viewport)
    {
        if (Visible && !mediaOnly && viewport.Visible && viewport.MediaOnly)
            PlayerSurfaceHost.RestoreParentFocus(parentWindow, Handle);
        mediaOnly = viewport.MediaOnly;
        if (!viewport.Visible || viewport.Width <= 0 || viewport.Height <= 0)
        {
            HideSurface();
            return;
        }

        // Coordinates are physical pixels in the SDL client area, including its letterboxing.
        PlayerSurfaceHost.Place(Handle, viewport.X, viewport.Y, viewport.Width, viewport.Height);
        await ApplyMediaModeAsync();
        if (!Visible && !stopping) Show();
        if (interactiveAccount) accountView?.BringToFront();
    }

    private async Task ApplyMediaModeAsync()
    {
        if (stopping || view.CoreWebView2 == null) return;
        bool compact = mediaOnly;
        if (!AtMusic || loadingPage)
        {
            view.Visible = !compact;
            return;
        }
        if (documentMediaOnly == compact) return;
        int version = navigation;
        if (compact) view.Visible = false;
        try
        {
            string flag = compact ? "true" : "false";
            var response = await view.ExecuteScriptAsync($"window.__candyMediaSurface?.set({flag}) ?? false");
            if (version != navigation || compact != mediaOnly || stopping) return;
            if (response == "true") documentMediaOnly = compact;
            view.Visible = !compact || documentMediaOnly == true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException) { }
    }

    private void RequestPanel(bool visible)
    {
        if (!visible) HideSurface();
        outgoing.Writer.TryWrite(new("panel", Message: visible ? "show" : "hide"));
    }

    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        if (e.Control is WebView2 surface) surface.KeyDown += ServiceKeyDown;
    }

    private void ServiceKeyDown(object? sender, KeyEventArgs e)
    {
        if (stopping || mediaOnly || (e.KeyData != Keys.Escape && e.KeyData != (Keys.Control | Keys.Shift | Keys.A))) return;
        e.Handled = true;
        e.SuppressKeyPress = true;
        // WebView2 blocks the browser process in accelerator handlers. Close after returning.
        BeginInvoke(() =>
        {
            if (stopping) return;
            if (interactiveAccount) CloseAccountPanel();
            else RequestPanel(false);
        });
    }

    private async Task RunAsync()
    {
        try
        {
            await pipe.ConnectAsync(8000, closing.Token);
            using var reader = new StreamReader(pipe, Encoding.UTF8, false, leaveOpen: true);
            using var writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            try
            {
                await InitializeWebAsync();
            }
            catch (Exception ex) when (!closing.IsCancellationRequested)
            {
                string message = ex is WebView2RuntimeNotFoundException
                    ? "Microsoft Edge WebView2 Evergreen Runtime을 설치한 뒤 다시 열어 주세요."
                    : $"재생 창을 초기화할 수 없습니다. {ex.GetBaseException().Message}";
                await writer.WriteLineAsync(JsonSerializer.Serialize(new PlayerMessage("error", Message: message), PlayerProtocol.Json));
                return;
            }
            await writer.WriteLineAsync(JsonSerializer.Serialize(new PlayerMessage("ready"), PlayerProtocol.Json));
            _ = WriteMessagesAsync(writer);
            clock.Start();
            while (await reader.ReadLineAsync(closing.Token) is { } line)
            {
                if (line.Length > 8192) continue;
                PlayerCommand? command = JsonSerializer.Deserialize<PlayerCommand>(line, PlayerProtocol.Json);
                if (command is null) continue;
                try { await ExecuteAsync(command); }
                catch (Exception ex) when (!closing.IsCancellationRequested) { Report("재생 명령을 처리할 수 없습니다. " + ex.GetBaseException().Message); }
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or TimeoutException or ObjectDisposedException or JsonException) { }
        finally { if (!IsDisposed && !stopping) Close(); }
    }

    private async Task WriteMessagesAsync(StreamWriter writer)
    {
        try
        {
            await foreach (var item in outgoing.Reader.ReadAllAsync(closing.Token))
                await writer.WriteLineAsync(JsonSerializer.Serialize(item, PlayerProtocol.Json).AsMemory(), closing.Token);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
        {
            if (!stopping) Close();
        }
    }

    private async Task InitializeWebAsync()
    {
        string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Candy", "WebView2");
        view.CreationProperties = new CoreWebView2CreationProperties { UserDataFolder = profile };
        await view.EnsureCoreWebView2Async();
        var core = view.CoreWebView2;
        core.Settings.AreHostObjectsAllowed = false;
        core.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Dark;
        await core.AddScriptToExecuteOnDocumentCreatedAsync(playerScripts);
        core.WebMessageReceived += WebMessageReceived;
        core.PermissionRequested += (_, e) =>
        {
            // The user has already requested this track from the native player.
            if (e.PermissionKind == CoreWebView2PermissionKind.Autoplay && selectedId.Length > 0
                && Uri.TryCreate(e.Uri, UriKind.Absolute, out var origin) && origin.Scheme == "https"
                && origin.Host == "music.youtube.com" && origin.IsDefaultPort)
            {
                e.SavesInProfile = false;
                e.State = CoreWebView2PermissionState.Allow;
            }
        };
        core.NavigationStarting += (_, e) =>
        {
            if (e.Uri != "about:blank" && !Allowed(e.Uri)) { e.Cancel = true; return; }
            navigation++;
            documentMediaOnly = null;
            view.Visible = !mediaOnly;
            navigationId = e.NavigationId;
            loadingPage = true;
            navigationPhase = "Pending";
            httpStatus = 0;
            waitingSince = DateTime.UtcNow;
            lastError = null;
        };
        core.DOMContentLoaded += async (_, e) =>
        {
            if (e.NavigationId != navigationId || !AtMusic || stopping) return;
            // First-party music can start before slower subresources finish loading.
            // Install is idempotent in case document creation initially saw a transient origin.
            try
            {
                await core.ExecuteScriptAsync(playerScripts);
                if (e.NavigationId == navigationId && !stopping && navigationPhase == "Pending")
                {
                    loadingPage = false;
                    navigationPhase = "DomReady";
                }
                await ApplyMediaModeAsync();
            }
            catch (Exception ex) when (ex is InvalidOperationException or COMException) { }
        };
        core.NavigationCompleted += async (_, e) =>
        {
            if (e.NavigationId != navigationId) return;
            loadingPage = false;
            navigationPhase = e.IsSuccess ? "Complete" : "Failed";
            httpStatus = Math.Clamp(e.HttpStatusCode, 0, 599);
            if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                ReportPlayback($"YouTube Music 페이지를 열 수 없습니다 ({e.WebErrorStatus}). 연결을 확인하고 새로고침해 주세요.");
            else if (selectedId.Length > 0 && view.Source?.Host is "consent.youtube.com" or "consent.google.com" or "accounts.google.com")
                ReportPlayback("재생 정보의 서비스 화면에서 YouTube Music의 동의 또는 로그인 안내를 확인해 주세요.");
            await ApplyMediaModeAsync();
        };
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            if (e.IsUserInitiated && Allowed(e.Uri)) core.Navigate(e.Uri);
        };
        core.LaunchingExternalUriScheme += (_, e) => e.Cancel = true;
        core.DownloadStarting += (_, e) => e.Cancel = true;
        core.ProcessFailed += (_, e) =>
        {
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
            {
                outgoing.Writer.TryWrite(new("error", Message: "재생 엔진이 종료되었습니다. 곡을 다시 선택해 주세요."));
                Close();
            }
        };
    }

    private void ReloadForAccountChange()
    {
        // A gated watch page can leave the primary controller on first-party consent or
        // account pages. Successful profile changes should retry that native selection too.
        if (stopping || !PlayerProtocol.IsVideoId(selectedId)) return;
        bool play = pendingTransport == "play" || (pendingTransport == null && (awaitingStart || lastState?.Playing == true));
        pendingTransport = play ? "play" : "pause";
        pendingSeek = lastState?.Position > 0 ? lastState.Position : null;
        applyVolume = true;
        awaitingStart = play;
        loadingPage = true;
        view.CoreWebView2.Navigate(MusicAddress.Watch(selectedId));
    }

    private static bool Allowed(string address) => Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0
        && uri.Host is "music.youtube.com" or "consent.youtube.com" or "consent.google.com"
            or "accounts.google.com" or "accounts.youtube.com" or "myaccount.google.com" or "www.youtube.com";

    private bool AtMusic => view.Source is { Scheme: "https", Host: "music.youtube.com", IsDefaultPort: true };
    private async Task ExecuteAsync(PlayerCommand command)
    {
        if (await HandleAccountCommandAsync(command)) return;
        var core = view.CoreWebView2;
        switch (command.Action)
        {
            case "liked-songs":
                StartLikedSongsRequest(command.Text);
                break;
            case "diagnose":
                await SendDiagnosticAsync();
                break;
            case "viewport" when command.Viewport is { } viewport:
                await ApplyViewportAsync(viewport);
                break;
            case "hide":
                HideSurface();
                break;
            case "open" when PlayerProtocol.IsVideoId(command.Text):
                CloseAccountPanel();
                ResetState(command.Text!);
                awaitingStart = true;
                pendingTransport = "play";
                core.Navigate(MusicAddress.Watch(selectedId));
                break;
            case "show":
                CloseAccountPanel();
                if (view.Source?.Scheme != "https") core.Navigate(MusicAddress.Home);
                RequestPanel(true);
                break;
            case "search":
                CloseAccountPanel();
                ResetState("");
                core.Navigate(MusicAddress.FromSearch(command.Text));
                RequestPanel(true);
                break;
            case "stop":
                CloseAccountPanel();
                ResetState("");
                core.Navigate("about:blank");
                Publish(PlayerProtocol.Empty);
                RequestPanel(false);
                break;
            case "play":
            case "pause":
                pendingTransport = command.Action;
                awaitingStart = command.Action == "play";
                waitingSince = DateTime.UtcNow;
                if (!loadingPage && AtMusic && await ControlAsync(command.Action, 0)) pendingTransport = null;
                break;
            case "volume" when double.IsFinite(command.Value):
                volume = Math.Clamp(command.Value, 0, 1);
                applyVolume = true;
                if (AtMusic && await ControlAsync("volume", volume)) applyVolume = false;
                break;
            case "seek" when double.IsFinite(command.Value):
                pendingSeek = Math.Max(0, command.Value);
                if (AtMusic && !loadingPage && await ControlAsync("seek", pendingSeek.Value))
                    pendingSeek = null;
                break;
        }
    }

    private void ResetState(string id)
    {
        navigation++;
        selectedId = id;
        awaitingStart = false;
        completedId = null;
        loadingPage = true;
        pendingTransport = null;
        pendingSeek = null;
        applyVolume = true;
        lastState = null;
        lastError = null;
        waitingSince = DateTime.UtcNow;
    }

    private sealed record MediaProbe(bool Controller, int ReadyState, int PlayerState, int MediaError, bool ServiceError, string? Playability);

    private async Task SendDiagnosticAsync()
    {
        string surface = view.Source?.Host switch
        {
            "music.youtube.com" => "Music",
            "accounts.google.com" or "accounts.youtube.com" => "Account",
            "consent.google.com" or "consent.youtube.com" => "Consent",
            _ => view.Source?.Scheme == "about" ? "Blank" : "Other"
        };
        MediaProbe? probe = null;
        if (AtMusic)
        {
            try
            {
                string json = await view.CoreWebView2.ExecuteScriptAsync("window.__candyPlayer?.diagnostics() ?? null");
                probe = JsonSerializer.Deserialize<MediaProbe>(json, PlayerProtocol.Json);
            }
            catch (Exception ex) when (ex is InvalidOperationException or COMException or JsonException) { }
        }
        string media = probe?.ReadyState switch { 0 => "Empty", 1 => "Metadata", 2 => "Current", 3 => "Future", 4 => "Enough", _ => "None" };
        int state = probe?.PlayerState is -1 or 0 or 1 or 2 or 3 or 5 ? probe.PlayerState : -2;
        string playability = probe?.Playability switch
        {
            "OK" or "LoginRequired" or "AgeCheckRequired" or "Unplayable" or "Error" or "Other" => probe.Playability,
            _ => "Unknown"
        };
        // Allowlisted statuses only. Page URLs, search terms, metadata and error text are never included.
        string summary = $"surface={surface};navigation={navigationPhase};http={httpStatus};bridge={(probe == null ? "Absent" : "Ready")}"
                         + $";controller={probe?.Controller == true};media={media};playerState={state};mediaError={Math.Clamp(probe?.MediaError ?? 0, 0, 4)};serviceError={probe?.ServiceError == true};playability={playability}";
        outgoing.Writer.TryWrite(new("diagnostic", Message: summary));
    }

    private async Task<bool> ControlAsync(string action, double value)
    {
        // Every action is selected by our switch. The value is a finite invariant-format number.
        string script = $"window.__candyPlayer?.control('{action}',{value.ToString("R", CultureInfo.InvariantCulture)}) ?? false";
        return await view.CoreWebView2.ExecuteScriptAsync(script) == "true";
    }

    private async Task PollAsync()
    {
        if (reading || stopping) return;
        if (awaitingStart && DateTime.UtcNow - waitingSince > TimeSpan.FromSeconds(15) && lastError is null)
            ReportPlayback("이 곡을 아직 재생할 수 없습니다. 재생 정보에서 서비스 상태를 확인해 주세요.");
        if (loadingPage || !AtMusic) return;
        reading = true;
        int version = navigation;
        try
        {
            string json = await view.CoreWebView2.ExecuteScriptAsync("window.__candyPlayer?.read() ?? null");
            if (version != navigation || !AtMusic || closing.IsCancellationRequested) return;
            var state = JsonSerializer.Deserialize<PlayerSnapshot>(json, PlayerProtocol.Json);
            if (state is null) return;
            if (!PlayerProtocol.IsVideoId(state.VideoId)) return;
            if (state.VideoId != selectedId)
            {
                // YouTube Music can advance its own mix or a user can navigate the service panel.
                // Only Candy's queue owns the selection. Stop unrelated audio and keep its metadata out.
                if (state.Playing) await ControlAsync("pause", 0);
                if (version != navigation || lastState is not { } previous || previous.VideoId != selectedId || previous.Ended) return;
                if (previous.Duration > 0 && previous.Position >= previous.Duration - 1)
                    Publish(previous with { Playing = false, Position = previous.Duration, Ended = true });
                else
                {
                    Publish(previous with { Playing = false });
                    ReportPlayback("YouTube Music의 재생 곡이 변경되었습니다. 선택한 곡을 다시 재생해 주세요.");
                }
                return;
            }
            if (state.Error is { Length: > 0 } reason) ReportPlayback(reason);
            if (state.Playing) awaitingStart = false;
            if (applyVolume && await ControlAsync("volume", volume) && version == navigation) applyVolume = false;
            if (pendingSeek is { } position && state.Duration > 0 && await ControlAsync("seek", position)
                && version == navigation && pendingSeek == position)
                pendingSeek = null;
            string? wanted = pendingTransport;
            if (wanted != null && await ControlAsync(wanted, 0) && version == navigation && wanted == pendingTransport)
                pendingTransport = null;
            if (version != navigation || closing.IsCancellationRequested) return;
            Publish(state);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or JsonException) { }
        finally { reading = false; }
    }

    private void WebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (loadingPage || !AtMusic || !Uri.TryCreate(e.Source, UriKind.Absolute, out var source)
            || source.Scheme != "https" || source.Host != "music.youtube.com" || !source.IsDefaultPort)
            return;
        try
        {
            using var document = JsonDocument.Parse(e.WebMessageAsJson);
            var message = document.RootElement;
            if (message.ValueKind != JsonValueKind.Object || !message.TryGetProperty("type", out var kind)) return;
            if (kind.GetString() == "gesture")
                ReportPlayback("이 곡은 Candy 안의 재생 화면에서 한 번 눌러 시작해 주세요.");
            else if (kind.GetString() == "media-failure")
                ReportPlayback("이 곡을 재생하지 못했습니다. 재생 정보에서 서비스 안내를 확인해 주세요.");
            else if (kind.GetString() == "ended" && message.TryGetProperty("state", out var data))
            {
                var state = data.Deserialize<PlayerSnapshot>(PlayerProtocol.Json);
                if (state?.Ended == true && state.VideoId == selectedId) Publish(state);
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException) { }
    }

    private void Publish(PlayerSnapshot state)
    {
        if (state == lastState) return;
        if (state.Ended)
        {
            if (completedId == state.VideoId) return;
            completedId = state.VideoId;
        }
        else if (state.Playing) completedId = null;
        lastState = state;
        outgoing.Writer.TryWrite(new("state", state));
    }

    private void ReportPlayback(string message)
    {
        if (!PlayerProtocol.IsVideoId(selectedId)) { Report(message); return; }
        if (message == lastError) return;
        lastError = message;
        outgoing.Writer.TryWrite(new("playback-error", Message: message, VideoId: selectedId));
    }

    private void Report(string message)
    {
        if (message == lastError) return;
        lastError = message;
        outgoing.Writer.TryWrite(new("notice", Message: message));
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        stopping = true;
        clock.Stop();
        closing.Cancel();
        outgoing.Writer.TryComplete();
        pipe.Dispose();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            clock.Dispose();
            CancelLikedSongsRequest();
            DisposeAccount();
        }
        base.Dispose(disposing);
    }
}
