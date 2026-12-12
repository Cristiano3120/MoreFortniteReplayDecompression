namespace MoreFortniteReplayDecompression.Players;

/// <summary>An eliminated player who was brought back at a reboot van.</summary>
/// <param name="T">Replay time when the reboot was done (the player is back).</param>
/// <param name="Rebooter">The teammate who used the reboot van, <c>null</c> if unknown.</param>
/// <param name="Rebooted">The player who was brought back.</param>
public sealed record RebootEvent(float T, PlayerStats? Rebooter, PlayerStats Rebooted);
