using System.IO.Pipes;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Candy.Online;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

internal static class Program
{
    private const string trackId = "CandyTest01";
    private const string watch = "https://music.youtube.com/watch?v=" + trackId;
    private const string fixturePage = "https://music.youtube.com/watch.html?v=" + trackId;
    private static string stage = "window initialisation";

    private static bool receivedWatch;
    private static int navigationStatus;
    private static string lastNavigation = "none";
    private static int states, matchedStates;
    private static double lastDuration, lastPosition;

    [STAThread]
    private static int Main()
    {
        var exitCode = 1;
        var profile = Path.Combine(Path.GetTempPath(), "CandyFixture-" + Guid.NewGuid().ToString("N"));
        var fixture = Path.Combine(profile, "fixture");
        Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", Path.Combine(profile, "browser"));
        try
        {
            Directory.CreateDirectory(fixture);
            using (var video = typeof(Program).Assembly.GetManifestResourceStream("Candy.Fixture.clock.webm")!)
            using (var bytes = new MemoryStream())
            {
                video.CopyTo(bytes);
                // WebView2 virtual hosts can stall local media range reads. Chromium decodes the
                // generated VP8/Opus stream from the document, using the same real HTMLMediaElement.
                File.WriteAllText(Path.Combine(fixture, "watch.html"),
                    "<!doctype html><html id='candy-fixture'><meta charset=utf-8><video controls preload=auto src='data:video/webm;base64,"
                    + Convert.ToBase64String(bytes.ToArray()) + "'></video></html>");
            }
            ApplicationConfiguration.Initialize();
            var pipeName = PlayerProtocol.PipePrefix + Guid.NewGuid().ToString("N");
            using var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            var playerType = Assembly.Load("Candy.Web").GetType("Candy.Web.PlayerWindow", throwOnError: true)!;
            using var host = new Form { Text = "Candy test host", ClientSize = new Size(980, 620) };
            host.Show();
            using var form = (Form)Activator.CreateInstance(playerType, pipeName, host.Handle)!;
            var browser = FindBrowser(form) ?? throw new InvalidOperationException();
            browser.CoreWebView2InitializationCompleted += (_, args) =>
            {
                if (!args.IsSuccess) return;
                InstallFixture(browser, fixture);
            };

            form.Shown += async (_, _) =>
            {
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(75));
                try
                {
                    await VerifyTransport(pipe, browser, host, form, deadline.Token);
                    exitCode = 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"Fixture {ex.GetType().Name}: HTTP={navigationStatus}, navigation={lastNavigation}, watch requested={receivedWatch}, states={states}, matched={matchedStates}, duration={lastDuration:F1}, position={lastPosition:F2}.");
                    try { await PrintMediaStatus(browser); }
                    catch (Exception) { Console.Error.WriteLine("Fixture DOM snapshot unavailable."); }
                }
                finally { form.Close(); }
            };
            Application.Run(form);
        }
        catch (Exception) { }
        finally
        {
            // The renderer may still have a profile file open. The runner temp directory is ephemeral.
            try { if (Directory.Exists(profile)) Directory.Delete(profile, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        if (exitCode == 0)
            Console.WriteLine("Real embedded VP8/Opus media started in the dock, advanced under the account panel and while hidden, paused, sought, and resumed.");
        else
            Console.Error.WriteLine($"Packaged WebView2 fixture failed during {stage}.");
        return exitCode;
    }

    private static WebView2? FindBrowser(Control root)
    {
        if (root is WebView2 browser) return browser;
        foreach (Control child in root.Controls)
            if (FindBrowser(child) is { } nested) return nested;
        return null;
    }

    private static void InstallFixture(WebView2 browser, string fixture)
    {
        // WebView2 serves files under the same virtual HTTPS origin as the shipped bridge.
        // Only the extensionless watch route is translated so WebView2 assigns text/html.
        var core = browser.CoreWebView2;
        core.SetVirtualHostNameToFolderMapping("music.youtube.com", fixture, CoreWebView2HostResourceAccessKind.Deny);
        core.NavigationCompleted += (_, e) => navigationStatus = e.HttpStatusCode;
        core.NavigationStarting += (_, e) =>
        {
            if (e.Uri == fixturePage) { lastNavigation = "local"; return; }
            if (e.Uri == "about:blank") { lastNavigation = "blank"; return; }
            e.Cancel = true;
            if (e.Uri != watch) { lastNavigation = "rejected"; return; }
            receivedWatch = true;
            lastNavigation = "watch";
            browser.BeginInvoke(() => core.Navigate(fixturePage));
        };
    }

    private static async Task PrintMediaStatus(WebView2 browser)
    {
        // Only fixed booleans and numeric media state leave this ephemeral test profile.
        const string script = """
            (() => {
                const v = document.querySelector('video');
                return { locationMatched: location.href === 'https://music.youtube.com/watch.html?v=CandyTest01',
                    fixture: document.documentElement.id === 'candy-fixture', idMatched: new URL(location.href).searchParams.get('v') === 'CandyTest01',
                    bridge: !!window.__candyPlayer, video: !!v, ready: v?.readyState ?? -1,
                    network: v?.networkState ?? -1, error: v?.error?.code ?? 0,
                    paused: v?.paused ?? true, muted: v?.muted ?? false, ended: v?.ended ?? false,
                    position: Number.isFinite(v?.currentTime) ? v.currentTime : -1,
                    duration: Number.isFinite(v?.duration) ? v.duration : -1,
                    frames: v?.getVideoPlaybackQuality().totalVideoFrames ?? -1 };
            })()
            """;
        var json = await browser.ExecuteScriptAsync(script).WaitAsync(TimeSpan.FromSeconds(3));
        Console.Error.WriteLine($"Fixture media {json}.");
    }

    private static async Task VerifyTransport(NamedPipeServerStream pipe, WebView2 browser, Form parent, Form engine, CancellationToken token)
    {
        stage = "WebView2 readiness";
        await pipe.WaitForConnectionAsync(token);
        using var reader = new StreamReader(pipe, Encoding.UTF8, false, leaveOpen: true);
        using var writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
        async Task<PlayerMessage?> Read() =>
            JsonSerializer.Deserialize<PlayerMessage>(await reader.ReadLineAsync(token) ?? throw new EndOfStreamException(), PlayerProtocol.Json);
        async Task Command(string action, string? text = null, double value = 0, PlayerViewport? viewport = null) =>
            await writer.WriteLineAsync(JsonSerializer.Serialize(new PlayerCommand(action, text, value, viewport), PlayerProtocol.Json).AsMemory(), token);
        async Task WaitForViewport(PlayerViewport area)
        {
            await Command("viewport", viewport: area);
            while (CandyWindowProbe.IsWindowVisible(engine.Handle) != area.Visible ||
                   (area.Visible && !CandyWindowProbe.MatchesBounds(parent.Handle, engine.Handle, area.X, area.Y, area.Width, area.Height)))
                await Task.Delay(50, token);
        }
        async Task WaitForScript(string script)
        {
            while (await browser.ExecuteScriptAsync(script).WaitAsync(token) != "true")
                await Task.Delay(75, token);
        }
        async Task VerifyAccount(string flag, string expected)
        {
            await browser.ExecuteScriptAsync("window.ytcfg = {get: key => key === 'LOGGED_IN' ? " + flag + " : undefined};").WaitAsync(token);
            await Command("account");
            while (await Read() is { } message)
                if (message is { Type: "account", Account: { } account } && account.Status == expected) return;
            throw new EndOfStreamException();
        }
        async Task<PlayerSnapshot> StateWhere(Func<PlayerSnapshot, bool> match)
        {
            while (await Read() is { } message)
            {
                if (message is not { Type: "state", State: { } s }) continue;
                states++;
                if (s.VideoId != trackId) continue;
                matchedStates++;
                lastDuration = s.Duration;
                lastPosition = s.Position;
                if (match(s)) return s;
            }
            throw new EndOfStreamException();
        }

        if ((await Read())?.Type != "ready") throw new InvalidOperationException();
        stage = "child window ownership";
        if (CandyWindowProbe.FindChild(parent.Handle, (uint)Environment.ProcessId) != engine.Handle ||
            CandyWindowProbe.IsWindowVisible(engine.Handle)) throw new InvalidOperationException();

        stage = "public sign-in route";
        var full = new PlayerViewport(40, 65, 710, 350, true);
        var dock = new PlayerViewport(20, 55, 320, 210, true, MediaOnly: true);
        await WaitForViewport(full);
        await PublicSignInProbe.ObserveAsync(engine, browser, () => Command("signin"), token);
        await Command("cancel-signin");
        await WaitForViewport(full with { Visible = false });

        stage = "visible media startup";
        await WaitForViewport(dock);
        await Command("volume", value: .05);
        await Command("open", trackId);
        var first = await StateWhere(s => s.Playing && Math.Abs(s.Duration - 15) < .1);
        await StateWhere(s => s.Playing && s.Position >= first.Position + .5);

        stage = "compact media viewport";
        await WaitForScript("""
            (() => {
              const r = document.querySelector('video[data-candy-media-root]')?.getBoundingClientRect();
              return !!r && Math.abs(r.width - innerWidth) < 2 && Math.abs(r.height - innerHeight) < 2;
            })()
            """);
        await WaitForViewport(full);
        await WaitForScript("!document.querySelector('[data-candy-media-root]') && document.documentElement.id === 'candy-fixture'");

        stage = "audio during account navigation";
        await Command("signin");
        while (await Read() is { } panel)
            if (panel is { Type: "panel", Message: "show" }) break;
        await WaitForViewport(full);
        if (!engine.Controls.OfType<WebView2>().Any(v => v != browser && v.Visible))
            throw new InvalidOperationException("The account pane did not appear over playback.");
        var covered = await StateWhere(s => s.Playing);
        await StateWhere(s => s.Playing && s.Position > covered.Position + .5);
        await Command("cancel-signin");

        stage = "background audio continuity";
        await WaitForViewport(full with { Visible = false });
        var hidden = await StateWhere(s => s.Playing);
        await StateWhere(s => s.Playing && s.Position > hidden.Position + .5);
        await WaitForViewport(dock);

        stage = "pause";
        await Command("pause");
        var paused = await StateWhere(s => !s.Playing && !s.Ended);
        await Task.Delay(800, token);
        // Unchanged snapshots are de-duplicated on the pipe. Observe the same bridge once more.
        var json = await browser.ExecuteScriptAsync("window.__candyPlayer.read()").WaitAsync(token);
        var observed = JsonSerializer.Deserialize<PlayerSnapshot>(json, PlayerProtocol.Json);
        if (observed is not { Playing: false } || observed.VideoId != trackId ||
            Math.Abs(observed.Position - paused.Position) > .15) throw new InvalidOperationException();

        stage = "same-profile liked songs";
        await LibraryProbe.VerifyAsync(browser, token);

        stage = "account state";
        // Isolated official-origin fixtures cover each provider flag without credentials.
        await VerifyAccount("false", "guest");
        await VerifyAccount("true", "signed-in");
        await VerifyAccount("undefined", "unknown");

        stage = "seek";
        await Command("seek", value: 8);
        await StateWhere(s => !s.Playing && Math.Abs(s.Position - 8) < .2);
        stage = "resume";
        await Command("play");
        await StateWhere(s => s.Playing && s.Position > 8.5);
        stage = "local document";
        if (!receivedWatch || await browser.ExecuteScriptAsync("document.documentElement.id === 'candy-fixture'").WaitAsync(token) != "true")
            throw new InvalidOperationException();
        stage = "decoded frames";
        await WaitForViewport(new PlayerViewport(20, 55, 640, 320, true));
        await StateWhere(s => s.Playing && s.Position > 9);
        string frames = await browser.ExecuteScriptAsync("document.querySelector('video').getVideoPlaybackQuality().totalVideoFrames").WaitAsync(token);
        if (!int.TryParse(frames, out int count) || count < 2) throw new InvalidOperationException();
    }
}
