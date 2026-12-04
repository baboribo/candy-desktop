using System.Diagnostics;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Globalization;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Candy.Online;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Candy.Web;

internal sealed class PlayerWindow : Form
{
    private readonly WebView2 view = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = PlayerToolbarRenderer.Background };
    private readonly ToolStrip toolbar = new()
    {
        Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(8, 5, 8, 5),
        Renderer = new PlayerToolbarRenderer(), ForeColor = PlayerToolbarRenderer.Ink,
        BackColor = PlayerToolbarRenderer.Background,
    };
    private readonly ToolStripLabel sourceLabel = new("YouTube Music")
    {
        ForeColor = PlayerToolbarRenderer.Ink, Margin = new Padding(2, 0, 8, 0), Padding = new Padding(10, 4, 2, 4),
    };
    private readonly ToolStripButton external = new("기본 브라우저에서 열기 ↗")
    {
        Alignment = ToolStripItemAlignment.Right, ForeColor = PlayerToolbarRenderer.AccentText, Enabled = false,
        ToolTipText = "Candy 재생을 멈추고 현재 곡이나 페이지를 기본 브라우저에서 엽니다.",
    };
    private readonly Label status = new()
    {
        Dock = DockStyle.Bottom, Height = 32, Padding = new Padding(12, 0, 12, 0),
        TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Visible = false,
        BackColor = PlayerToolbarRenderer.Surface, ForeColor = PlayerToolbarRenderer.Ink,
    };
    private readonly Panel browserHandoff = new() { Dock = DockStyle.Fill, BackColor = PlayerToolbarRenderer.Background, Visible = false };
    private string publicAddress = MusicAddress.Home;
    private bool handingOff;
    private bool externalControl;
    private readonly PrivateFontCollection fonts = new();
    private readonly string fontPath = Path.Combine(AppContext.BaseDirectory, "Resources", "CandyPlayerSans.ttf");
    private Font? interfaceFont;
    private bool registeredFont;
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern int AddFontResourceEx(string name, uint flags, IntPtr reserved);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern bool RemoveFontResourceEx(string name, uint flags, IntPtr reserved);
    private readonly ToolStripButton back = new("← 뒤로") { Enabled = false };
    private readonly ToolStripButton reload = new("새로고침") { Enabled = false };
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
    private bool backgroundShow;
    protected override bool ShowWithoutActivation => backgroundShow;

    public PlayerWindow(string pipeName)
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        if (File.Exists(fontPath))
        {
            // WinForms measures text with GDI and also creates GDI+ font objects.
            registeredFont = AddFontResourceEx(fontPath, 0x10 /* FR_PRIVATE */, IntPtr.Zero) > 0;
            fonts.AddFontFile(fontPath);
            if (fonts.Families.FirstOrDefault() is { } family)
            {
                interfaceFont = new Font(family, 9.5f);
                Font = toolbar.Font = interfaceFont;
            }
        }
        Text = "Candy · YouTube Music";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        MinimumSize = LogicalToDeviceUnits(new Size(520, 400));
        var ideal = LogicalToDeviceUnits(new Size(970, 720));
        var workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        Size = new Size(Math.Min(ideal.Width, workArea.Width), Math.Min(ideal.Height, workArea.Height));
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = view.DefaultBackgroundColor;
        toolbar.Items.AddRange([sourceLabel, back, reload, external]);
        foreach (ToolStripButton button in new[] { back, reload, external }) button.Padding = new Padding(7, 4, 7, 4);
        external.Click += async (_, _) => await OpenExternalAsync();
        back.Click += (_, _) => { if (view.CanGoBack) view.GoBack(); };
        reload.Click += (_, _) => { if (view.CoreWebView2 is not null) view.Reload(); };
        SetupHandoffPanel();
        var centre = new Panel { Dock = DockStyle.Fill };
        centre.Controls.Add(browserHandoff);
        centre.Controls.Add(view);
        Controls.Add(centre);
        Controls.Add(status);
        Controls.Add(toolbar);
        ClientSizeChanged += (_, _) => { if (status.Visible) MeasureStatus(); };
        pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        Shown += async (_, _) => await RunAsync();
        clock.Tick += async (_, _) => await PollAsync();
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
        await core.AddScriptToExecuteOnDocumentCreatedAsync(PlayerPage.Install);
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
        core.HistoryChanged += (_, _) => back.Enabled = !externalControl && core.CanGoBack;
        core.SourceChanged += (_, _) =>
        {
            if (!Uri.TryCreate(core.Source, UriKind.Absolute, out var page)) return;
            if (MusicAddress.PublicPage(page) is { } address) publicAddress = address;
            sourceLabel.Text = page.Host.StartsWith("accounts.", StringComparison.Ordinal) ? "Google 로그인" :
                page.Host.StartsWith("consent.", StringComparison.Ordinal) ? "Google 동의" : "YouTube Music";
        };
        core.NavigationStarting += (_, e) =>
        {
            if (e.Uri != "about:blank" && !Allowed(e.Uri)) { e.Cancel = true; return; }
            navigation++;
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
                await core.ExecuteScriptAsync(PlayerPage.Install);
                if (e.NavigationId == navigationId && !stopping && navigationPhase == "Pending")
                {
                    loadingPage = false;
                    navigationPhase = "DomReady";
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or COMException) { }
        };
        core.NavigationCompleted += (_, e) =>
        {
            if (e.NavigationId != navigationId) return;
            loadingPage = false;
            navigationPhase = e.IsSuccess ? "Complete" : "Failed";
            httpStatus = Math.Clamp(e.HttpStatusCode, 0, 599);
            if (!e.IsSuccess && e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                Report($"YouTube Music 페이지를 열 수 없습니다 ({e.WebErrorStatus}). 연결을 확인하고 새로고침해 주세요.");
            else if (selectedId.Length > 0 && view.Source?.Host is "consent.youtube.com" or "consent.google.com" or "accounts.google.com")
                Report("YouTube Music 창을 열고 서비스 안내를 확인해 주세요.");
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
                Report("재생 엔진이 종료되었습니다. 창을 닫고 곡을 다시 선택해 주세요.");
            }
        };
        reload.Enabled = external.Enabled = true;
    }

    private void SetupHandoffPanel()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1 };
        var group = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.None, WrapContents = false, FlowDirection = FlowDirection.TopDown };
        var label = new Label
        {
            Text = "재생은 기본 브라우저에서 조작하세요.", AutoSize = true, ForeColor = PlayerToolbarRenderer.Ink,
            Margin = new Padding(0, 0, 0, 12),
        };
        var restore = new Button
        {
            Text = "Candy에서 다시 열기", AutoSize = true, Padding = new Padding(6, 3, 6, 3), FlatStyle = FlatStyle.Flat,
            BackColor = PlayerToolbarRenderer.Accent, ForeColor = PlayerToolbarRenderer.Background,
            UseVisualStyleBackColor = false, Anchor = AnchorStyles.None,
        };
        restore.FlatAppearance.BorderSize = 0;
        if (SystemInformation.HighContrast)
            restore.ForeColor = SystemColors.HighlightText;
        else
        {
            restore.FlatAppearance.MouseOverBackColor = PlayerToolbarRenderer.AccentText;
            restore.FlatAppearance.MouseDownBackColor = Color.FromArgb(232, 86, 148);
        }
        restore.Click += (_, _) => RestoreEmbedded();
        group.Controls.Add(label);
        group.Controls.Add(restore);
        layout.Controls.Add(group, 0, 0);
        browserHandoff.Controls.Add(layout);
    }

    private async Task OpenExternalAsync()
    {
        if (handingOff || stopping) return;
        var core = view.CoreWebView2;
        if (core is null) return;
        string? page = MusicAddress.PublicPage(view.Source);
        string? target = page is not null && page != MusicAddress.Home ? page
            : PlayerProtocol.IsVideoId(selectedId) ? MusicAddress.Watch(selectedId)
            : MusicAddress.PublicPage(new Uri(publicAddress));
        if (target is null) return;
        handingOff = true;
        external.Enabled = false;
        try
        {
            int version = navigation;
            core.IsMuted = true;
            pendingTransport = "pause";
            if (AtMusic && !loadingPage) await ControlAsync("pause", 0);
            if (stopping || version != navigation) return;
            using var browser = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            pendingTransport = null;
            if (lastState is { } current) Publish(current with { Playing = false, Ended = false });
            externalControl = true;
            publicAddress = target;
            core.Stop();
            core.Navigate("about:blank");
            view.Visible = false;
            browserHandoff.Visible = true;
            back.Enabled = reload.Enabled = false;
            Report("기본 브라우저에서 열었습니다. 재생과 일시 정지는 브라우저에서 조작하세요.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException)
        {
            Report("기본 브라우저를 열 수 없습니다. Windows 기본 앱 설정을 확인해 주세요.");
        }
        finally
        {
            if (!stopping)
            {
                if (!externalControl) core.IsMuted = false;
                external.Enabled = !externalControl;
            }
            handingOff = false;
        }
    }

    private void SetEmbedded()
    {
        externalControl = false;
        browserHandoff.Visible = false;
        view.Visible = true;
        view.CoreWebView2.IsMuted = false;
        back.Enabled = view.CanGoBack;
        external.Enabled = reload.Enabled = true;
        status.Visible = false;
    }

    private void RestoreEmbedded()
    {
        SetEmbedded();
        pendingTransport = PlayerProtocol.IsVideoId(selectedId) ? "play" : null;
        view.CoreWebView2.Navigate(publicAddress);
    }

    private static bool Allowed(string address) => Uri.TryCreate(address, UriKind.Absolute, out var uri)
        && uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0
        && uri.Host is "music.youtube.com" or "consent.youtube.com" or "consent.google.com"
            or "accounts.google.com" or "accounts.youtube.com" or "myaccount.google.com" or "www.youtube.com";

    private bool AtMusic => view.Source is { Scheme: "https", Host: "music.youtube.com", IsDefaultPort: true };
    private void BringForward()
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Show();
        Activate();
    }

    private async Task ExecuteAsync(PlayerCommand command)
    {
        var core = view.CoreWebView2;
        switch (command.Action)
        {
            case "diagnose":
                await SendDiagnosticAsync();
                break;
            case "open" when PlayerProtocol.IsVideoId(command.Text):
                ResetState(command.Text!);
                awaitingStart = true;
                pendingTransport = "play";
                SetEmbedded();
                publicAddress = MusicAddress.Watch(selectedId);
                core.Navigate(publicAddress);
                // The first launch already shows this form. Queue changes preserve focus and minimization.
                if (!Visible)
                {
                    backgroundShow = true;
                    try { Show(); }
                    finally { backgroundShow = false; }
                }
                break;
            case "search":
                ResetState("");
                SetEmbedded();
                publicAddress = MusicAddress.FromSearch(command.Text);
                core.Navigate(publicAddress);
                BringForward();
                break;
            case "show":
                if (!externalControl && view.Source?.Scheme != "https") core.Navigate(MusicAddress.Home);
                BringForward();
                break;
            case "stop":
                ResetState("");
                SetEmbedded();
                publicAddress = MusicAddress.Home;
                core.Navigate("about:blank");
                Publish(PlayerProtocol.Empty);
                Hide();
                break;
            case "play" when externalControl:
                RestoreEmbedded();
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
            case "seek" when AtMusic && double.IsFinite(command.Value):
                await ControlAsync("seek", command.Value);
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
        applyVolume = true;
        lastState = null;
        lastError = null;
        waitingSince = DateTime.UtcNow;
    }

    private sealed record MediaProbe(bool Controller, int ReadyState, int PlayerState, int MediaError, bool ServiceError);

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
        // Allowlisted statuses only. Page URLs, search terms, metadata and error text are never included.
        string summary = $"surface={surface};navigation={navigationPhase};http={httpStatus};bridge={(probe == null ? "Absent" : "Ready")}"
                         + $";controller={probe?.Controller == true};media={media};playerState={state};mediaError={Math.Clamp(probe?.MediaError ?? 0, 0, 4)};serviceError={probe?.ServiceError == true}";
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
        if (reading || stopping || handingOff || externalControl) return;
        if (awaitingStart && DateTime.UtcNow - waitingSince > TimeSpan.FromSeconds(15) && lastError is null)
            Report("YouTube Music 창을 열어 곡의 재생 가능 여부를 확인해 주세요.");
        if (loadingPage || !AtMusic) return;
        reading = true;
        int version = navigation;
        try
        {
            string json = await view.CoreWebView2.ExecuteScriptAsync("window.__candyPlayer?.read() ?? null");
            if (version != navigation || handingOff || externalControl || !AtMusic || closing.IsCancellationRequested) return;
            var state = JsonSerializer.Deserialize<PlayerSnapshot>(json, PlayerProtocol.Json);
            if (state is null) return;
            if (state.Error is { Length: > 0 } reason) Report(reason);
            if (!PlayerProtocol.IsVideoId(state.VideoId)) return;
            // A previous page's late snapshot can arrive while the next watch page is loading.
            if (pendingTransport != null && selectedId.Length > 0 && state.VideoId != selectedId) return;
            selectedId = state.VideoId;
            if (state.Playing) awaitingStart = false;
            if (applyVolume && await ControlAsync("volume", volume) && version == navigation) applyVolume = false;
            string? wanted = pendingTransport;
            if (wanted != null && await ControlAsync(wanted, 0) && version == navigation && wanted == pendingTransport)
                pendingTransport = null;
            if (version != navigation || handingOff || externalControl || closing.IsCancellationRequested) return;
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
                Report("YouTube Music 창의 재생 버튼을 눌러 주세요.");
            else if (kind.GetString() == "media-failure")
                Report("이 곡을 재생하지 못했습니다. YouTube Music 창에서 서비스 안내를 확인해 주세요.");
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

    private void Report(string message)
    {
        if (message == lastError) return;
        lastError = message;
        status.Text = message;
        MeasureStatus();
        status.Visible = true;
        outgoing.Writer.TryWrite(new("notice", Message: message));
    }

    private void MeasureStatus()
    {
        int available = Math.Max(1, ClientSize.Width - status.Padding.Horizontal);
        const TextFormatFlags format = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
        int height = TextRenderer.MeasureText(status.Text, status.Font, new Size(available, int.MaxValue), format).Height;
        int padding = LogicalToDeviceUnits(10);
        status.Height = Math.Min(height, status.Font.Height * 3) + padding;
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
            if (toolbar.Renderer is PlayerToolbarRenderer renderer) renderer.Dispose();
        }
        base.Dispose(disposing);
        if (disposing)
        {
            interfaceFont?.Dispose();
            fonts.Dispose();
            if (registeredFont) RemoveFontResourceEx(fontPath, 0x10, IntPtr.Zero);
            registeredFont = false;
        }
    }
}
