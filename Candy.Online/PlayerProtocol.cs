using System.Text.Json;

namespace Candy.Online;

public sealed record PlayerSnapshot(string VideoId, string Title, string Artist, bool Playing,
    double Position, double Duration, bool Ended, string? Error);

public sealed record PlayerCommand(string Action, string? Text = null, double Value = 0);
public sealed record PlayerMessage(string Type, PlayerSnapshot? State = null, string? Message = null);

public static class PlayerProtocol
{
    public const string PipePrefix = "CandyMusic-";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static readonly PlayerSnapshot Empty = new("", "", "", false, 0, 0, false, null);

    public static bool IsVideoId(string? id) => id is { Length: 11 }
        && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
