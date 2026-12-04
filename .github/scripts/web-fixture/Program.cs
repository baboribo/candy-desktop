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
            File.WriteAllText(Path.Combine(fixture, "watch.html"),
                "<!doctype html><html id='candy-fixture'><meta charset=utf-8><video controls muted preload=none src='/clock.webm'></video></html>");
            using (var video = typeof(Program).Assembly.GetManifestResourceStream("Candy.Fixture.clock.webm")!)
            using (var file = File.Create(Path.Combine(fixture, "clock.webm")))
                video.CopyTo(file);
            ApplicationConfiguration.Initialize();
            var pipeName = PlayerProtocol.PipePrefix + Guid.NewGuid().ToString("N");
            using var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            var playerType = Assembly.Load("Candy.Web").GetType("Candy.Web.PlayerWindow", throwOnError: true)!;
            using var form = (Form)Activator.CreateInstance(playerType, pipeName)!;
            var browser = FindBrowser(form) ?? throw new InvalidOperationException();
            browser.CoreWebView2InitializationCompleted += (_, args) =>
            {
                if (!args.IsSuccess) return;
                InstallFixture(browser, fixture);
            };

            form.Shown += async (_, _) =>
            {
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(35));
                try
                {
                    await VerifyTransport(pipe, browser, deadline.Token);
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
            Console.WriteLine("Packaged WebView2 fixture passed: the real media clock advanced, paused, sought and resumed via Candy IPC.");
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

    private static async Task VerifyTransport(NamedPipeServerStream pipe, WebView2 browser, CancellationToken token)
    {
        stage = "WebView2 readiness";
        await pipe.WaitForConnectionAsync(token);
        using var reader = new StreamReader(pipe, Encoding.UTF8, false, leaveOpen: true);
        using var writer = new StreamWriter(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
        async Task<PlayerMessage?> Read() =>
            JsonSerializer.Deserialize<PlayerMessage>(await reader.ReadLineAsync(token) ?? throw new EndOfStreamException(), PlayerProtocol.Json);
        async Task Command(string action, string? text = null, double value = 0) =>
            await writer.WriteLineAsync(JsonSerializer.Serialize(new PlayerCommand(action, text, value), PlayerProtocol.Json).AsMemory(), token);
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
        stage = "initial media clock";
        await Command("volume", value: 0);
        await Command("open", trackId);
        var first = await StateWhere(s => s.Playing && Math.Abs(s.Duration - 15) < .1);
        await StateWhere(s => s.Playing && s.Position >= first.Position + .5);

        stage = "pause";
        await Command("pause");
        var paused = await StateWhere(s => !s.Playing && !s.Ended);
        await Task.Delay(800, token);
        // Unchanged snapshots are de-duplicated on the pipe. Observe the same bridge once more.
        var json = await browser.ExecuteScriptAsync("window.__candyPlayer.read()").WaitAsync(token);
        var observed = JsonSerializer.Deserialize<PlayerSnapshot>(json, PlayerProtocol.Json);
        if (observed is not { Playing: false } || observed.VideoId != trackId ||
            Math.Abs(observed.Position - paused.Position) > .15) throw new InvalidOperationException();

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
        string frames = await browser.ExecuteScriptAsync("document.querySelector('video').getVideoPlaybackQuality().totalVideoFrames").WaitAsync(token);
        if (!int.TryParse(frames, out int count) || count < 2) throw new InvalidOperationException();
    }
}
