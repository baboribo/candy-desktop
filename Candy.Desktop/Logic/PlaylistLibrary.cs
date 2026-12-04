using System.Text.Json;

namespace Candy.Desktop.Logic;

public sealed record PersonalPlaylist(Guid Id, string Name, IReadOnlyList<Song> Songs);

public sealed class PlaylistLibrary
{
    private readonly string directory;
    private readonly string path;
    private List<PersonalPlaylist> lists = [];
    public IReadOnlyList<PersonalPlaylist> Lists => lists;
    public string? LoadError { get; private set; }

    public PlaylistLibrary(string stateDirectory)
    {
        directory = stateDirectory;
        path = Path.Combine(directory, "playlists.json");
        Refresh();
    }

    public void Refresh()
    {
        try { lists = Read(); LoadError = null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            LoadError = "저장한 플레이리스트를 읽을 수 없습니다.";
        }
    }

    public Guid Create(string name, params Song[] songs) => Change(items =>
    {
        var id = Guid.NewGuid();
        items.Add(new PersonalPlaylist(id, NameFor(items, name, id), songs.DistinctBy(s => s.Id).ToArray()));
        return id;
    });

    public void Rename(Guid id, string name) => Change(items =>
    {
        int i = Index(items, id);
        items[i] = items[i] with { Name = NameFor(items, name, id) };
        return true;
    });

    public int Add(Guid id, IEnumerable<Song> songs) => Change(items =>
    {
        int i = Index(items, id);
        var original = items[i].Songs;
        var updated = original.Concat(songs).DistinctBy(s => s.Id).ToArray();
        items[i] = items[i] with { Songs = updated };
        return updated.Length - original.Count;
    });

    public void Remove(Guid id, string songId) => Change(items =>
    {
        int i = Index(items, id);
        items[i] = items[i] with { Songs = items[i].Songs.Where(s => s.Id != songId).ToArray() };
        return true;
    });

    public void Move(Guid id, string songId, int direction) => Change(items =>
    {
        int i = Index(items, id);
        var songs = items[i].Songs.ToList();
        int from = songs.FindIndex(s => s.Id == songId);
        if (from < 0) return false;
        int to = Math.Clamp(from + Math.Sign(direction), 0, songs.Count - 1);
        (songs[from], songs[to]) = (songs[to], songs[from]);
        items[i] = items[i] with { Songs = songs };
        return true;
    });

    public void Delete(Guid id) => Change(items => items.RemoveAll(p => p.Id == id));

    private static string NameFor(List<PersonalPlaylist> items, string value, Guid id)
    {
        var name = value.Trim();
        if (name.Length == 0) throw new ArgumentException("플레이리스트 이름을 입력해 주세요.");
        if (name.Length > 80) throw new ArgumentException("이름을 80자 이내로 입력해 주세요.");
        if (items.Any(p => p.Id != id && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("이미 사용 중인 플레이리스트 이름입니다.");
        return name;
    }

    private static int Index(List<PersonalPlaylist> lists, Guid id)
    {
        int index = lists.FindIndex(list => list.Id == id);
        return index >= 0 ? index : throw new ArgumentException("이 플레이리스트를 찾을 수 없습니다.");
    }

    private List<PersonalPlaylist> Read()
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            var result = JsonSerializer.Deserialize<List<PersonalPlaylist>>(stream);
            if (result == null || result.Any(p => p is null || p.Id == Guid.Empty || string.IsNullOrWhiteSpace(p.Name)
                || p.Songs is null || p.Songs.Any(s => s is null || string.IsNullOrWhiteSpace(s.Id) || string.IsNullOrWhiteSpace(s.Title))))
                throw new JsonException("Invalid playlist file.");
            return result;
        }
        catch (FileNotFoundException) { return []; }
        catch (DirectoryNotFoundException) { return []; }
    }

    // Re-read under an exclusive lock so a second open window keeps the first window's edits.
    private T Change<T>(Func<List<PersonalPlaylist>, T> edit)
    {
        Directory.CreateDirectory(directory);
        using var guard = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        var updated = Read();
        T result = edit(updated);
        var temp = Path.Combine(directory, $".playlists-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(output, updated);
                output.Flush(true);
            }
            File.Move(temp, path, true);
            lists = updated;
            LoadError = null;
            return result;
        }
        finally { File.Delete(temp); }
    }
}
