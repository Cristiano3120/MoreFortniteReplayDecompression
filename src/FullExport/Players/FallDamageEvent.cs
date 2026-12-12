namespace MoreFortniteReplayDecompression.Players;

/// <summary>Damage a player took from falling or from landing with the glider.</summary>
/// <param name="T">Replay time in seconds since the start of the recording.</param>
/// <param name="Amount">Health lost. A fall that would deal more than the player had left only counts with what was left.</param>
public readonly record struct FallDamageEvent(float T, float Amount);
