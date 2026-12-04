using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace Candy.Online;

/// <summary>Owns the visible YouTube Music window. Events are raised on worker threads.</summary>
public sealed class MusicPlayerClient : IDisposable
{
    private readonly CancellationTokenSource lifetime = new();
    private readonly Channel<Pending> commands = Channel.CreateUnbounded<Pending>(
        new UnboundedChannelOptions { SingleReader = true, AllowSynchronousContinuations = false });
    private int disposed;
    private Session? session;
    private double volume = 1;

    public event Action<PlayerSnapshot>? StateChanged;
    public event Action<string>? Failed;
    public event Action<string>? Notice;
    public MusicPlayerClient() => _ = Task.Run(ProcessCommandsAsync);

    public Task OpenAsync(string videoId) => PlayerProtocol.IsVideoId(videoId)
        ? Send(new("open", videoId))
        : Task.FromException(new ArgumentException("올바른 YouTube 동영상 ID가 필요합니다.", nameof(videoId)));
    public Task OpenSearchAsync(string query) => Send(new("search", query.Trim()));
    public Task PlayAsync() => Send(new("play"));
    public Task PauseAsync() => Send(new("pause"));
    public Task StopAsync() => Send(new("stop"));
    public Task SeekAsync(double seconds) => double.IsFinite(seconds)
        ? Send(new("seek", Value: Math.Max(0, seconds))) : Task.CompletedTask;
    public Task SetVolumeAsync(double normalizedVolume) => double.IsFinite(normalizedVolume)
        ? Send(new("volume", Value: Math.Clamp(normalizedVolume, 0, 1))) : Task.CompletedTask;
    public Task ShowAsync() => Send(new("show"));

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
                    if (session is null && pending.Command.Action is "open" or "show" or "search")
                    {
                        session = await StartAsync(lifetime.Token);
                        await session.WriteAsync(new("volume", Value: volume), lifetime.Token);
                    }
                    if (session is not null)
                    {
                        if (pending.Command.Action is "show" or "search") session.PermitForeground();
                        await session.WriteAsync(pending.Command, lifetime.Token);
                    }
                    pending.Done.TrySetResult();
                }
                catch (Exception ex)
                {
                    session?.Dispose();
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
            throw new PlatformNotSupportedException("YouTube Music 재생 창은 Windows에서 사용할 수 있습니다.");
        string executable = Path.Combine(AppContext.BaseDirectory, "web", "Candy.Web.exe");
        if (!File.Exists(executable))
            throw new FileNotFoundException("재생 창을 찾을 수 없습니다. Candy ZIP 전체를 압축 해제해 주세요.", executable);

        string pipeName = PlayerProtocol.PipePrefix + Guid.NewGuid().ToString("N");
        var pipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        Process? process = null;
        Session? connected = null;
        try
        {
            var start = new ProcessStartInfo(executable) { UseShellExecute = false };
            start.ArgumentList.Add(pipeName);
            process = Process.Start(start) ?? throw new IOException("YouTube Music 재생 창을 열 수 없습니다.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(40));
            var connect = pipe.WaitForConnectionAsync(timeout.Token);
            var exited = process.WaitForExitAsync(timeout.Token);
            if (await Task.WhenAny(connect, exited) != connect)
            {
                timeout.Token.ThrowIfCancellationRequested();
                throw new IOException("재생 창이 시작 중 종료되었습니다. Windows 시스템 요구 사항을 확인해 주세요.");
            }
            await connect;
            connected = new Session(pipe, process);
            string? first = await connected.Reader.ReadLineAsync(timeout.Token);
            var greeting = first is null ? null : JsonSerializer.Deserialize<PlayerMessage>(first, PlayerProtocol.Json);
            if (greeting?.Type != "ready")
                throw new IOException(greeting?.Message ?? "재생 창에 연결할 수 없습니다.");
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
                throw new TimeoutException("재생 창 시작 시간이 초과되었습니다. WebView2 설치 상태를 확인해 주세요.", ex);
            throw;
        }
    }

    private async Task ListenAsync(Session active, CancellationToken token)
    {
        string final = "재생 창이 닫혔습니다.";
        try
        {
            while (await active.Reader.ReadLineAsync(token) is { } line)
            {
                var message = JsonSerializer.Deserialize<PlayerMessage>(line, PlayerProtocol.Json);
                if (message?.Type == "state" && message.State is { } state) StateChanged?.Invoke(state);
                else if (message?.Type == "notice" && message.Message is { } note) Notice?.Invoke(note);
                else if (message?.Type == "closed") break;
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException or JsonException)
        {
            if (ex is IOException) final = "재생 창과의 연결이 끊어졌습니다.";
        }
        finally
        {
            active.Disconnected = true;
            if (!token.IsCancellationRequested && !active.ClosedLocally)
            {
                StateChanged?.Invoke(PlayerProtocol.Empty);
                Failed?.Invoke(final);
            }
        }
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
        public volatile bool Disconnected;
        public volatile bool ClosedLocally;
        public void PermitForeground()
        {
            if (OperatingSystem.IsWindows()) AllowSetForegroundWindow(process.Id);
        }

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

    // Windows grants focus to the foreground caller. Delegate it only for an explicit "open window" action.
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int processId);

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
