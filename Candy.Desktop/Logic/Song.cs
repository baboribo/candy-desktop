using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json.Serialization;
using Candy.Online;

namespace Candy.Desktop.Logic;

public sealed record Song(string Id, string Title, string Artist, string Genre, double Seconds, string Cover, string? TrackFile = null)
{
    [JsonIgnore]
    public bool IsOnline => TrackFile is null;

    public static Song FromOnline(OnlineSong song) => new(
        song.VideoId, song.Title, song.Artist, "YouTube Music",
        ParseDuration(song.Duration), song.ThumbnailUrl);

    private static double ParseDuration(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return 0;
        var parts = value.Trim().Split(':');
        if (parts.Length > 3) return 0;
        double seconds = 0;
        foreach (var part in parts)
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                return 0;
            seconds = seconds * 60 + number;
        }
        return seconds;
    }
}

internal static class Originals
{
    public static readonly IReadOnlyList<Song> Tracks =
    [
        new("night-drive", "Night Drive", "Candy Sound System", "Synthwave", 78.95, "night-drive", "night-drive.mp3"),
        new("chrome-bloom", "Chrome Bloom", "Candy Sound System", "Liquid DnB", 75.56, "chrome-bloom", "chrome-bloom.mp3"),
        new("soft-focus", "Soft Focus", "Candy Sound System", "Downtempo", 80.29, "soft-focus", "soft-focus.mp3"),
        new("afterimage", "Afterimage", "Candy Sound System", "Deep house", 80.84, "afterimage", "afterimage.mp3")
    ];
}
