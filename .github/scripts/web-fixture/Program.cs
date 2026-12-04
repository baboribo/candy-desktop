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
    private static string stage = "window initialisation";

    [STAThread]
    private static int Main()
    {
        var exitCode = 1;
        var profile = Path.Combine(Path.GetTempPath(), "CandyFixture-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", profile);
        try
        {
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
                InstallFixture(browser.CoreWebView2);
            };

            form.Shown += async (_, _) =>
            {
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                try
                {
                    await VerifyTransport(pipe, browser, deadline.Token);
                    exitCode = 0;
                }
                catch (Exception) { /* Only the fixed stage name is written to CI logs. */ }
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

    private static void InstallFixture(CoreWebView2 core)
    {
        // The origin check and all media commands belong to the shipped helper. This test host
        // supplies one HTML document with a real media element. All other page requests return 404.
        var document = Encoding.UTF8.GetBytes(
            "<!doctype html><meta charset=utf-8><video controls muted preload=none src='data:audio/wav;base64,"
            + Convert.ToBase64String(CreateWave()) + "'></video>");
        foreach (var scheme in new[] { "https://*", "http://*" })
            core.AddWebResourceRequestedFilter(scheme, CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        core.WebResourceRequested += (_, e) =>
        {
            var expected = e.Request.Method == "GET" && e.Request.Uri == watch;
            e.Response = expected
                ? core.Environment.CreateWebResourceResponse(new MemoryStream(document, writable: false), 200, "OK",
                    "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store")
                : core.Environment.CreateWebResourceResponse(null, 404, "Not Found", "Cache-Control: no-store");
        };
    }

    private static byte[] CreateWave()
    {
        const int rate = 8000;
        const int samples = 15 * rate;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        writer.Write("RIFF"u8);
        writer.Write(36 + 2 * samples);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1); // PCM
        writer.Write((short)1);
        writer.Write(rate);
        writer.Write(2 * rate);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(2 * samples);
        for (int i = 0; i < samples; i++)
            writer.Write((short)(450 * Math.Sin(2 * Math.PI * 220 * i / rate)));
        return stream.ToArray();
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
                if (message is { Type: "state", State: { } s } && s.VideoId == trackId && match(s)) return s;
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
    }
}
