namespace MoreFortniteReplayDecompression.Players;

/// <summary>A knocked player who got up again without being eliminated.</summary>
/// <param name="T">Replay time when the knocked player got up.</param>
/// <param name="Reviver">
/// The teammate closest to the knocked player at that moment, <c>null</c> if no teammate was close (or no positions are known).
/// The replay does not name the reviver, see <see cref="PlayerStats.RevivesGiven"/>.
/// </param>
/// <param name="Revived">The player who was knocked.</param>
public sealed record ReviveEvent(float T, PlayerStats? Reviver, PlayerStats Revived);
