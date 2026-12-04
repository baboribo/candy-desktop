using System.Text.Json;

namespace Candy.Online;

public sealed record PlayerSnapshot(string VideoId, string Title, string Artist, bool Playing,
    double Position, double Duration, bool Ended, string? Error);

/// <summary>Physical pixels in the Candy window's client area. A hidden surface may continue playing.</summary>
public sealed record PlayerViewport(int X, int Y, int Width, int Height, bool Visible, bool MediaOnly = false);

/// <summary>Public YouTube Music identity. Authentication data stays in the WebView2 profile.</summary>
public sealed record PlayerAccount(string Status, string? DisplayName = null)
{
    public static readonly PlayerAccount Unknown = new("unknown");
    public static readonly PlayerAccount Guest = new("guest");
    public bool IsSignedIn => Status == "signed-in";
}

public sealed record PlayerCommand(string Action, string? Text = null, double Value = 0, PlayerViewport? Viewport = null);
public sealed record PlayerMessage(string Type, PlayerSnapshot? State = null, string? Message = null, PlayerAccount? Account = null,
    LikedSongsResult? Library = null, string? VideoId = null);

public static class PlayerProtocol
{
    public const string PipePrefix = "CandyMusic-";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static readonly PlayerSnapshot Empty = new("", "", "", false, 0, 0, false, null);

    public static bool IsVideoId(string? id) => id is { Length: 11 }
        && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
