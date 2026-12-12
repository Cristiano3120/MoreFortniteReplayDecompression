namespace MoreFortniteReplayDecompression.Players;

/// <summary>One tick of the storm surge that damaged a player.</summary>
/// <param name="T">Replay time in seconds since the start of the recording.</param>
/// <param name="Health">Health lost.</param>
/// <param name="Shield">Shield lost.</param>
public readonly record struct SurgeHitEvent(float T, float Health, float Shield)
{
    /// <summary>Health and shield lost together.</summary>
    public float Amount => Health + Shield;
}
