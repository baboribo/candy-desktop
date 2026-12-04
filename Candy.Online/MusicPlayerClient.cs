using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace Candy.Online;

/// <summary>Drives the media engine embedded in Candy's window. Events are raised on worker threads.</summary>
public sealed class MusicPlayerClient : IDisposable
{
    private readonly CancellationTokenSource lifetime = new();
    private readonly Channel<Pending> commands = Channel.CreateUnbounded<Pending>(
        new UnboundedChannelOptions { SingleReader = true, AllowSynchronousContinuations = false });
    private int disposed;
    private Session? session;
    private double volume = 1;
    private nint parentWindow;
    private PlayerViewport viewport = new(0, 0, 0, 0, false);

    public nint ParentWindow { set => Interlocked.Exchange(ref parentWindow, value); }

    public event Action<PlayerSnapshot>? StateChanged;
    public event Action<string>? Failed;
    public event Action<string>? Notice;
    public event Action<string, string>? PlaybackErrorReceived;
    public event Action<PlayerAccount>? AccountChanged;
    public event Action<bool>? PanelRequested;
    public event Action<LikedSongsResult>? LikedSongsReceived;
    public MusicPlayerClient() => _ = Task.Run(ProcessCommandsAsync);

    public Task OpenAsync(string videoId) => PlayerProtocol.IsVideoId(videoId)
        ? Send(new("open", videoId))
        : Task.FromException(new ArgumentException("올바른 YouTube 동영상 ID가 필요합니다.", nameof(videoId)));
    public Task PlayAsync() => Send(new("play"));
    public Task PauseAsync() => Send(new("pause"));
    public Task StopAsync() => Send(new("stop"));
    public Task SeekAsync(double seconds) => double.IsFinite(seconds)
        ? Send(new("seek", Value: Math.Max(0, seconds))) : Task.CompletedTask;
    public Task SetVolumeAsync(double normalizedVolume) => double.IsFinite(normalizedVolume)
        ? Send(new("volume", Value: Math.Clamp(normalizedVolume, 0, 1))) : Task.CompletedTask;
    public Task ShowAsync() => Send(new("show"));
    public Task HideAsync() => Send(new("hide"));
    public Task SignInAsync() => Send(new("signin"));
    public Task SignOutAsync() => Send(new("signout"));
    public Task CancelSignInAsync() => Send(new("cancel-signin"));
    public Task RefreshAccountAsync() => Send(new("account"));
    public Task RequestLikedSongsAsync(string requestId) => Send(new("liked-songs", requestId));

    public Task SetViewportAsync(PlayerViewport bounds)
    {
        var previous = Interlocked.Exchange(ref viewport, bounds);
        return previous == bounds ? Task.CompletedTask : Send(new("viewport", Viewport: bounds));
    }

    private Task Send(PlayerCommand command)
    {
        var pending = new Pending(command, new(TaskCreationOptions.RunContinuationsAsynchronously));
        if (!commands.Writer.TryWrite(pending))
            pending.Done.TrySetException(new ObjectDisposedException(nameof(MusicPlayerClient)));
        return pending.Done.Task;
    }

    private async Task ProcessCommandsAsync()
    {
        try
        {
            await foreach (var pending in commands.Reader.ReadAllAsync())
            {
                try
                {
                    lifetime.Token.ThrowIfCancellationRequested();
                    if (pending.Command.Action == "volume") volume = pending.Command.Value;
                    if (session?.Disconnected == true)
                    {
                        session.Dispose();
                        session = null;
                    }
                    if (session is null && pending.Command.Action is "open" or "show" or "account" or "signin" or "signout" or "liked-songs")
                    {
                        session = await StartAsync(lifetime.Token);
                        await session.WriteAsync(new("viewport", Viewport: Volatile.Read(ref viewport)), lifetime.Token);
                        await session.WriteAsync(new("volume", Value: volume), lifetime.Token);
                    }
                    // A resize can supersede a queued viewport while WebView2 is initialising.
                    if (session is not null && (pending.Command.Viewport is null || pending.Command.Viewport == Volatile.Read(ref viewport)))
                        await session.WriteAsync(pending.Command, lifetime.Token);
                    pending.Done.TrySetResult();
                }
                catch (Exception ex)
                {
                    if (session != null)
                    {
                        ReportDisconnect(session, lifetime.Token, "재생 엔진과의 연결이 끊어졌습니다.");
                        session.Dispose();
                    }
                    session = null;
                    pending.Done.TrySetException(ex);
                }
            }
        }
        finally
        {
            session?.Dispose();
            lifetime.Dispose();
        }
    }

    private async Task<Session> StartAsync(CancellationToken token)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("YouTube Music 재생은 Windows에서 사용할 수 있습니다.");
        var owner = Interlocked.CompareExchange(ref parentWindow, nint.Zero, nint.Zero);
        if (owner == nint.Zero) throw new InvalidOperationException("Candy 메인 창이 준비되지 않았습니다.");
        string executable = Path.Combine(AppContext.BaseDirectory, "web", "Candy.Web.exe");
        if (!File.Exists(executable))
            throw new FileNotFoundException("재생 엔진을 찾을 수 없습니다. Candy ZIP 전체를 압축 해제해 주세요.", executable);

        string pipeName = PlayerProtocol.PipePrefix + Guid.NewGuid().ToString("N");
        var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        Process? process = null;
        Session? connected = null;
        try
        {
            var start = new ProcessStartInfo(executable) { UseShellExecute = false };
            start.ArgumentList.Add(pipeName);
            start.ArgumentList.Add(owner.ToInt64().ToString(CultureInfo.InvariantCulture));
            process = Process.Start(start) ?? throw new IOException("YouTube Music 재생 엔진을 시작할 수 없습니다.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(40));
            var connect = pipe.WaitForConnectionAsync(timeout.Token);
            var exited = process.WaitForExitAsync(timeout.Token);
            if (await Task.WhenAny(connect, exited) != connect)
            {
                timeout.Token.ThrowIfCancellationRequested();
                throw new IOException("재생 엔진이 시작 중 종료되었습니다. Windows 시스템 요구 사항을 확인해 주세요.");
            }
            await connect;
            connected = new Session(pipe, process);
            string? first = await connected.Reader.ReadLineAsync(timeout.Token);
            var greeting = first is null ? null : JsonSerializer.Deserialize<PlayerMessage>(first, PlayerProtocol.Json);
            if (greeting?.Type != "ready")
                throw new IOException(greeting?.Message ?? "재생 엔진에 연결할 수 없습니다.");
            // Cancel the outstanding exit wait; the established pipe now tracks process lifetime.
            await timeout.CancelAsync();
            _ = ListenAsync(connected, token);
            return connected;
        }
        catch (Exception ex)
        {
            connected?.Dispose();
            if (connected is null)
            {
                pipe.Dispose();
                CloseProcess(process);
            }
            if (ex is OperationCanceledException && !token.IsCancellationRequested)
                throw new TimeoutException("재생 엔진 시작 시간이 초과되었습니다. WebView2 설치 상태를 확인해 주세요.", ex);
            throw;
        }
    }

    private async Task ListenAsync(Session active, CancellationToken token)
    {
        string final = "재생 엔진이 종료되었습니다.";
        try
        {
            while (await active.Reader.ReadLineAsync(token) is { } line)
            {
                var message = JsonSerializer.Deserialize<PlayerMessage>(line, PlayerProtocol.Json);
                if (message?.Type == "state" && message.State is { } state) StateChanged?.Invoke(state);
                else if (message?.Type == "notice" && message.Message is { } note) Notice?.Invoke(note);
                else if (message?.Type == "playback-error" && message.VideoId is { } video && message.Message is { Length: > 0 } problem)
                    PlaybackErrorReceived?.Invoke(video, problem);
                else if (message?.Type == "account" && message.Account?.Status is "unknown" or "guest" or "signed-in" or "blocked")
                    AccountChanged?.Invoke(message.Account);
                else if (message?.Type == "liked-songs" && message.Library is { } result)
                    LikedSongsReceived?.Invoke(result);
                else if (message?.Type == "panel" && message.Message is "show" or "hide")
                    PanelRequested?.Invoke(message.Message == "show");
                else if (message?.Type == "closed") break;
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException or JsonException)
        {
            if (ex is IOException) final = "재생 엔진과의 연결이 끊어졌습니다.";
        }
        finally
        {
            ReportDisconnect(active, token, final);
        }
    }

    private void ReportDisconnect(Session active, CancellationToken token, string reason)
    {
        if (!active.MarkDisconnected() || token.IsCancellationRequested) return;
        StateChanged?.Invoke(PlayerProtocol.Empty);
        Failed?.Invoke(reason);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        lifetime.Cancel();
        commands.Writer.TryComplete();
    }

    private sealed record Pending(PlayerCommand Command, TaskCompletionSource Done);
    private sealed class Session(NamedPipeServerStream pipe, Process process) : IDisposable
    {
        public readonly StreamReader Reader = new(pipe, Encoding.UTF8, false, leaveOpen: true);
        private readonly StreamWriter writer = new(pipe, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
        private int disconnected;
        public bool Disconnected => Volatile.Read(ref disconnected) != 0;
        public bool MarkDisconnected() => Interlocked.Exchange(ref disconnected, 1) == 0;
        public volatile bool ClosedLocally;
        public async Task WriteAsync(PlayerCommand command, CancellationToken token) =>
            await writer.WriteLineAsync(JsonSerializer.Serialize(command, PlayerProtocol.Json).AsMemory(), token);

        public void Dispose()
        {
            if (ClosedLocally) return;
            ClosedLocally = true;
            pipe.Dispose();
            CloseProcess(process);
        }
    }

    private static void CloseProcess(Process? process)
    {
        if (process is null) return;
        try
        {
            if (!process.HasExited)
            {
                process.CloseMainWindow();
                if (!process.WaitForExit(1000)) process.Kill();
            }
        }
        catch (InvalidOperationException) { }
        catch (System.ComponentModel.Win32Exception) { }
        finally { process.Dispose(); }
    }
}
