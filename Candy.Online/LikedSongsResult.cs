namespace Candy.Online;

/// <summary>A read-only snapshot of the active YouTube Music profile's liked songs.</summary>
public sealed record LikedSongsResult(string RequestId, string Status, OnlineSong[] Songs, bool Truncated = false);
