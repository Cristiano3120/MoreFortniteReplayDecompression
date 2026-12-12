namespace MoreFortniteReplayDecompression.Players;

/// <summary>
/// One edit of a player: the edit tool was taken out (<see cref="T"/>) and put away again, with or without confirming the edit.
/// </summary>
/// <param name="T">Replay time when the edit started (edit tool taken out).</param>
/// <param name="Duration">
/// Seconds the edit tool was held, <c>null</c> if the start is unknown (a confirmed edit whose tool change was not in the replay).
/// </param>
/// <param name="Successful"><c>true</c>: the edit was confirmed and the piece changed, <c>false</c>: the edit was cancelled.</param>
public readonly record struct EditEvent(float T, float? Duration, bool Successful);
