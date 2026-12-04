using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Candy.Desktop.Logic;

internal sealed record QueueEntry(long Order, Song Song);

internal sealed class ShelfState
{
    public List<Song> Saved { get; init; } = [];
    public List<Song> History { get; init; } = [];
    public List<Song> Previous { get; init; } = [];
    public List<QueueEntry> Queue { get; init; } = [];
    public Song? Current { get; init; }
    public double Position { get; init; }
    public double Volume { get; init; } = 0.75;
    public bool Shuffle { get; init; }
    public bool Repeat { get; init; }
}

internal sealed class ShelfStore(string directory)
{
    private readonly string filename = Path.Combine(directory, "library.json");

    public ShelfState? Load()
    {
        if (!File.Exists(filename)) return null;
        using var stream = File.OpenRead(filename);
        return JsonSerializer.Deserialize<ShelfState>(stream);
    }

    public void Save(ShelfState state)
    {
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, ".library-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, state);
                stream.Flush(true);
            }
            File.Move(temporary, filename, true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
