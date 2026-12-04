using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Candy.Online;
using osu.Framework.Audio.Track;

namespace Candy.Desktop.Logic;

/// <summary>All commands, Tick, and Changed run on the osu! update thread.</summary>
public sealed class MusicSession : IDisposable
{
    private readonly ITrackStore tracks;
    private readonly Action<Action> schedule;
    private readonly ShelfStore shelf;
    private readonly MusicSearch search = new();
    private readonly MusicPlayerClient web = new();
    private readonly List<QueueEntry> queue = [];
    private readonly List<Song> saved = [];
    private readonly List<Song> history = [];
    private readonly List<Song> previous = [];
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private Track? track;
    private CancellationTokenSource? searchRequest;
    private volatile bool disposed;
    private bool webActive, ended, dirty, volumePending, reportSaveError = true;
    private string? requestedVideo;
    private double storedPosition, remoteDuration, lastSnapshot, resumeAt, lastSave, lastEdit, lastVolume;
    private long sequence;
    private int generation;

    public IReadOnlyList<Song> Catalog => Originals.Tracks;
    public IReadOnlyList<Song> Saved => saved;
    public IReadOnlyList<Song> History => history;
    public IReadOnlyList<Song> Queue { get; private set; } = [];
    public IReadOnlyList<Song> Results { get; private set; } = [];
    public Song? Current { get; private set; }
    public bool IsPlaying { get; private set; }
    public bool Busy { get; private set; }
    public bool Searching { get; private set; }
    public bool Shuffle { get; private set; }
    public bool Repeat { get; private set; }
    public bool OnlineAvailable => OperatingSystem.IsWindows();
    public string Message { get; private set; } = "";
    public string Query { get; private set; } = "";
    public double Volume { get; private set; } = 0.75;
    public double Duration => track is { Length: > 0 } ? track.Length / 1000 :
        remoteDuration > 0 ? remoteDuration : Current?.Seconds ?? 0;
    public double Position
    {
        get
        {
            if (track != null) return Math.Max(0, track.CurrentTime / 1000);
            var position = storedPosition;
            if (webActive && IsPlaying) position += Math.Clamp(Now - lastSnapshot, 0, 1.5);
            return Duration > 0 ? Math.Clamp(position, 0, Duration) : Math.Max(0, position);
        }
    }
    public event Action? Changed;
    private double Now => clock.Elapsed.TotalSeconds;

    public MusicSession(ITrackStore tracks, Action<Action> schedule, string stateDirectory)
    {
        this.tracks = tracks;
        this.schedule = schedule;
        shelf = new ShelfStore(stateDirectory);
        web.StateChanged += OnWebSnapshot;
        web.Failed += OnWebFailure;
        web.Notice += OnWebNotice;
        ShelfState? state = null;
        try { state = shelf.Load(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Message = "이전 라이브러리를 읽을 수 없습니다.";
        }
        if (state == null)
        {
            Current = Catalog[0];
            AddUpcoming(Catalog.Skip(1));
        }
        else
        {
            saved.AddRange(ValidSongs(state.Saved).DistinctBy(s => s.Id));
            history.AddRange(ValidSongs(state.History).DistinctBy(s => s.Id).Take(200));
            previous.AddRange(ValidSongs(state.Previous).TakeLast(200));
            foreach (var entry in state.Queue ?? [])
                if (entry != null && Validate(entry.Song) is { } song)
                    queue.Add(new QueueEntry(entry.Order, song));
            sequence = queue.Count == 0 ? 0 : queue.Max(q => q.Order);
            Current = Validate(state.Current) ?? Catalog[0];
            storedPosition = double.IsFinite(state.Position) ? Math.Max(0, state.Position) : 0;
            if (Current.Seconds > 0 && storedPosition >= Current.Seconds - 0.3) storedPosition = 0;
            Volume = double.IsFinite(state.Volume) ? Math.Clamp(state.Volume, 0, 1) : 0.75;
            Repeat = state.Repeat;
            Shuffle = state.Shuffle;
        }
        RefreshQueue();
    }

    private static Song? Validate(Song? song)
    {
        if (song is null || string.IsNullOrWhiteSpace(song.Id) || string.IsNullOrWhiteSpace(song.Title)) return null;
        if (!song.IsOnline) return Originals.Tracks.FirstOrDefault(s => s.Id == song.Id);
        if (song.Id.Length != 11 || song.Id.Any(c => !(char.IsAsciiLetterOrDigit(c) || c == '-' || c == '_'))) return null;
        return song;
    }

    private static IEnumerable<Song> ValidSongs(IEnumerable<Song>? songs) =>
        (songs ?? []).Select(Validate).OfType<Song>();

    public void Play(Song song, IEnumerable<Song>? context = null)
    {
        if (context != null)
        {
            var collection = context.ToList();
            int selected = collection.FindIndex(s => s.Id == song.Id);
            if (selected >= 0)
            {
                PlayAt(selected, collection);
                return;
            }
        }
        Start(song);
    }

    public void PlayAt(int index, IReadOnlyList<Song> collection)
    {
        if ((uint)index >= collection.Count) return;
        queue.Clear();
        AddUpcoming(collection.Skip(index + 1));
        if (Shuffle) ShuffleQueue();
        Start(collection[index]);
    }

    private void Start(Song song, double position = 0, bool rememberPrevious = true)
    {
        if (rememberPrevious && Current != null && (track != null || webActive || history.Any(s => s.Id == Current.Id)) && Current.Id != song.Id)
            AppendPrevious(Current);
        var stopWeb = webActive && !song.IsOnline;
        generation++;
        webActive = false;
        ReleaseTrack();
        requestedVideo = null;
        resumeAt = 0;
        ended = false;
        IsPlaying = false;
        Current = song;
        storedPosition = Math.Max(0, position);
        remoteDuration = 0;
        Message = "";
        Busy = false;

        if (stopWeb) WebCommand(web.StopAsync, reportError: false);
        if (song.IsOnline)
        {
            if (!OnlineAvailable) { RefreshQueue(); Report("YouTube Music 재생은 Windows에서 사용할 수 있습니다."); return; }
            webActive = true;
            requestedVideo = song.Id;
            resumeAt = position;
            Busy = true;
            WebCommand(() => web.SetVolumeAsync(Volume), reportError: false);
            WebCommand(() => web.OpenAsync(song.Id));
        }
        else
        {
            try
            {
                track = tracks.Get(song.TrackFile!);
                if (track == null) throw new IOException("음원 파일을 찾을 수 없습니다.");
                track.Volume.Value = Volume;
                var currentGeneration = generation;
                track.Completed += () => Post(() => { if (generation == currentGeneration) NaturalEnd(); });
                track.Failed += () => Post(() => { if (generation == currentGeneration) FailPlayback("음원 재생에 실패했습니다."); });
                if (position > 0) track.Seek(position * 1000);
                track.Start();
                IsPlaying = true;
                AddToHistory(song);
            }
            catch (Exception ex) { FailPlayback("음원을 열 수 없습니다. " + ex.Message); return; }
        }
        RefreshQueue();
        Notify(save: true);
    }

    public void TogglePlayback()
    {
        if (Current == null) return;
        if (ended || (track == null && (!webActive || !Current.IsOnline)))
        {
            Start(Current, ended ? 0 : storedPosition, false);
            return;
        }
        if (Busy)
        {
            if (webActive) WebCommand(web.ShowAsync);
            return;
        }
        if (track != null)
        {
            if (IsPlaying) track.Stop(); else track.Start();
        }
        else if (webActive)
        {
            storedPosition = Position;
            lastSnapshot = Now;
            WebCommand(IsPlaying ? web.PauseAsync : web.PlayAsync);
        }
        IsPlaying = !IsPlaying;
        Notify(save: true);
    }

    public void Next() => Advance(false);

    private void NaturalEnd()
    {
        if (ended) return;
        ended = true;
        if (Repeat && Current != null)
        {
            Start(Current, rememberPrevious: false);
            return;
        }
        Advance(true);
    }

    private void Advance(bool finished)
    {
        if (queue.Count > 0) { PlayQueued(0); return; }
        if (finished)
        {
            storedPosition = Duration;
            if (webActive)
            {
                webActive = false;
                WebCommand(web.StopAsync, reportError: false);
            }
            IsPlaying = false;
            Busy = false;
            Notify(save: true);
        }
    }

    public void Previous()
    {
        if (Position > 3 || previous.Count == 0) { Seek(0); return; }
        var last = previous[^1];
        previous.RemoveAt(previous.Count - 1);
        if (Current != null) queue.Insert(0, new QueueEntry(queue.Count == 0 ? ++sequence : queue.Min(q => q.Order) - 1, Current));
        Start(last, rememberPrevious: false);
    }

    public void PlayQueued(int index)
    {
        if ((uint)index >= queue.Count) return;
        var song = queue[index].Song;
        queue.RemoveRange(0, index + 1);
        Start(song);
    }

    public void RemoveQueued(int index)
    {
        if ((uint)index >= queue.Count) return;
        queue.RemoveAt(index);
        RefreshQueue();
        Notify(save: true);
    }

    public void Enqueue(Song song)
    {
        AddUpcoming([song]);
        RefreshQueue();
        Notify(save: true);
    }

    private void AddUpcoming(IEnumerable<Song> songs)
    {
        foreach (var item in songs) queue.Add(new QueueEntry(++sequence, item));
    }

    private void RefreshQueue() => Queue = queue.Select(q => q.Song).ToArray();

    private void ShuffleQueue()
    {
        for (int i = queue.Count - 1; i > 0; --i)
        {
            int j = Random.Shared.Next(i + 1);
            (queue[i], queue[j]) = (queue[j], queue[i]);
        }
    }

    public void ToggleShuffle()
    {
        Shuffle = !Shuffle;
        if (Shuffle) ShuffleQueue();
        else queue.Sort((a, b) => a.Order.CompareTo(b.Order));
        RefreshQueue();
        Notify(save: true);
    }

    public void ToggleRepeat() { Repeat = !Repeat; Notify(save: true); }

    public void Seek(double seconds)
    {
        if (!double.IsFinite(seconds) || Current == null || Duration <= 0) return;
        double target = Math.Clamp(seconds, 0, Duration);
        if (track != null) track.Seek(target * 1000);
        else if (webActive && !Busy) WebCommand(() => web.SeekAsync(target));
        else if (webActive) resumeAt = target;
        storedPosition = target;
        lastSnapshot = Now;
        if (target < Duration) ended = false;
        MarkDirty();
    }

    public void SetVolume(double value)
    {
        if (!double.IsFinite(value)) return;
        Volume = Math.Clamp(value, 0, 1);
        if (track != null) track.Volume.Value = Volume;
        if (webActive) volumePending = true;
        MarkDirty();
    }

    public bool IsSaved(Song song) => saved.Any(s => s.Id == song.Id);

    public void ToggleSaved(Song song)
    {
        if (saved.RemoveAll(s => s.Id == song.Id) == 0) saved.Insert(0, song);
        Notify(save: true);
    }

    public void Search(string query)
    {
        searchRequest?.Cancel();
        searchRequest?.Dispose();
        searchRequest = null;
        Query = query.Trim();
        Message = "";
        Searching = false;
        if (Query.Length == 0) { Results = []; Notify(); return; }
        if (MusicSearch.TryParseUrl(Query, out var url))
        {
            Results = [Song.FromOnline(url)];
            Notify();
            return;
        }

        var isPlaylist = MusicSearch.TryParsePlaylistUrl(Query, out var playlistId);
        var local = isPlaylist ? Array.Empty<Song>() : Catalog.Concat(saved).DistinctBy(s => s.Id)
            .Where(s => $"{s.Title} {s.Artist} {s.Genre}".Contains(Query, StringComparison.OrdinalIgnoreCase)).ToArray();
        Results = local;
        Searching = true;
        searchRequest = new CancellationTokenSource();
        _ = FindSongs(Query, isPlaylist ? playlistId : null, local, searchRequest.Token);
        Notify();
    }

    private async Task FindSongs(string query, string? playlistId, Song[] local, CancellationToken token)
    {
        try
        {
            var results = playlistId == null ? await search.SearchAsync(query, token).ConfigureAwait(false) :
                await search.GetPlaylistAsync(playlistId, token).ConfigureAwait(false);
            Post(() =>
            {
                if (token.IsCancellationRequested) return;
                var tracksFound = results.Select(Song.FromOnline);
                Results = playlistId != null ? tracksFound.ToArray() : local.Concat(tracksFound).DistinctBy(s => s.Id).ToArray();
                Searching = false;
                Notify();
            });
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception)
        {
            Post(() =>
            {
                if (token.IsCancellationRequested) return;
                Searching = false;
                Report(playlistId != null ? "재생목록을 불러올 수 없습니다. YouTube Music에서 열어 주세요." :
                    "온라인 검색에 연결할 수 없습니다. YouTube Music에서 검색하거나 곡 링크를 붙여넣으세요.");
            });
        }
    }

    public void SearchOnWeb(string query)
    {
        if (!OnlineAvailable) { Report("YouTube Music 창은 Windows에서 사용할 수 있습니다."); return; }
        generation++;
        if (track != null)
        {
            storedPosition = Position;
            ReleaseTrack();
        }
        IsPlaying = false;
        Busy = false;
        ended = false;
        requestedVideo = null;
        webActive = true;
        resumeAt = 0;
        Message = "";
        WebCommand(() => web.SetVolumeAsync(Volume), reportError: false);
        WebCommand(() => web.OpenSearchAsync(query.Trim()));
        Notify(save: true);
    }

    public void OpenWebPlayer()
    {
        if (webActive) WebCommand(web.ShowAsync);
        else if (Current is { IsOnline: true } song) Start(song, Position, false);
        else SearchOnWeb(Query);
    }

    private void OnWebSnapshot(PlayerSnapshot snapshot) => Post(() =>
    {
        if (!webActive) return;
        if (string.IsNullOrEmpty(snapshot.VideoId))
        {
            if (IsPlaying && requestedVideo == null)
            {
                storedPosition = Position;
                IsPlaying = false;
                Notify(save: true);
            }
            return;
        }
        if (requestedVideo != null && snapshot.VideoId != requestedVideo) return;
        bool first = requestedVideo != null || Current?.Id != snapshot.VideoId;
        bool changed = first || Busy || IsPlaying != snapshot.Playing;
        if (first)
        {
            if (Current != null && Current.Id != snapshot.VideoId && history.Any(s => s.Id == Current.Id)) AppendPrevious(Current);
            if (Current?.Id != snapshot.VideoId)
                Current = new Song(snapshot.VideoId, snapshot.Title, snapshot.Artist, "YouTube Music", 0, $"https://i.ytimg.com/vi/{snapshot.VideoId}/mqdefault.jpg");
            requestedVideo = null;
            ended = false;
        }

        var song = Current!;
        var updated = song with {
            Title = string.IsNullOrWhiteSpace(snapshot.Title) ? song.Title : snapshot.Title,
            Artist = string.IsNullOrWhiteSpace(snapshot.Artist) ? song.Artist : snapshot.Artist,
            Seconds = FinitePositive(snapshot.Duration) ? snapshot.Duration : song.Seconds
        };
        if (song != updated)
        {
            Current = updated;
            int savedIndex = saved.FindIndex(s => s.Id == song.Id);
            if (savedIndex >= 0) saved[savedIndex] = updated;
            int historyIndex = history.FindIndex(s => s.Id == song.Id);
            if (historyIndex >= 0) history[historyIndex] = updated;
            changed = true;
        }
        remoteDuration = FinitePositive(snapshot.Duration) ? snapshot.Duration : updated.Seconds;
        storedPosition = FinitePositive(snapshot.Position) ? snapshot.Position : 0;
        lastSnapshot = Now;
        IsPlaying = snapshot.Playing;
        Busy = false;
        if (snapshot.Error is { Length: > 0 } error)
        {
            if (Message != error) { Report(error); return; }
        }
        else if (IsPlaying && Message.Length > 0) { Message = ""; changed = true; }

        if (IsPlaying && history.FirstOrDefault()?.Id != updated.Id) { AddToHistory(updated); changed = true; }
        if (resumeAt > 0 && remoteDuration > 0)
        {
            var target = Math.Min(resumeAt, remoteDuration);
            resumeAt = 0;
            WebCommand(() => web.SeekAsync(target));
        }
        if (snapshot.Ended && !ended) { NaturalEnd(); return; }
        if (changed) Notify(save: true);
    });

    private static bool FinitePositive(double number) => double.IsFinite(number) && number > 0;

    private void AppendPrevious(Song song)
    {
        previous.Add(song);
        if (previous.Count > 200) previous.RemoveAt(0);
    }

    private void AddToHistory(Song song)
    {
        history.RemoveAll(s => s.Id == song.Id);
        history.Insert(0, song);
        if (history.Count > 200) history.RemoveAt(history.Count - 1);
    }

    private void OnWebNotice(string message) => Post(() =>
    {
        if (!webActive) return;
        Busy = false;
        Report(message);
    });

    private void OnWebFailure(string error) => Post(() => { if (webActive) FailPlayback(error); });

    private async void WebCommand(Func<Task> command, bool reportError = true)
    {
        var version = generation;
        try { await command().ConfigureAwait(false); }
        catch (Exception ex)
        {
            if (reportError) Post(() => { if (version == generation) FailPlayback(ex.Message); });
        }
    }

    private void FailPlayback(string error)
    {
        storedPosition = Position;
        IsPlaying = Busy = webActive = false;
        requestedVideo = null;
        ReleaseTrack();
        RefreshQueue();
        Report(error);
    }

    private void Report(string error) { Message = error; Notify(); }

    private void ReleaseTrack()
    {
        track?.Dispose();
        track = null;
    }

    private void Post(Action action)
    {
        if (!disposed) schedule(() => { if (!disposed) action(); });
    }

    private void Notify(bool save = false)
    {
        if (save) MarkDirty();
        Changed?.Invoke();
    }

    private void MarkDirty() { dirty = true; lastEdit = Now; }

    public void Tick()
    {
        if (disposed) return;
        if (volumePending && Now - lastVolume >= 0.10)
        {
            volumePending = false;
            lastVolume = Now;
            if (webActive) WebCommand(() => web.SetVolumeAsync(Volume), reportError: false);
        }
        if ((dirty && Now - lastEdit >= 0.35) || (IsPlaying && Now - lastSave >= 15)) Save();
    }

    private void Save()
    {
        dirty = false;
        lastSave = Now;
        try
        {
            shelf.Save(new ShelfState {
                Current = Current, Volume = Volume, Repeat = Repeat, Shuffle = Shuffle, Position = Position,
                Saved = saved, History = history, Previous = previous, Queue = queue
            });
            reportSaveError = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (reportSaveError) { reportSaveError = false; Report("라이브러리를 저장할 수 없습니다. " + ex.Message); }
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Changed = null;
        searchRequest?.Cancel();
        searchRequest?.Dispose();
        web.StateChanged -= OnWebSnapshot;
        web.Failed -= OnWebFailure;
        web.Notice -= OnWebNotice;
        Save();
        ReleaseTrack();
        web.Dispose();
    }
}
