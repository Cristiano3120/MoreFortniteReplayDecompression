namespace MoreFortniteReplayDecompression.Players;

/// <summary>A stack of materials that flew to the player (looted or farmed: every pickaxe hit creates a pickup) or that the player dropped.</summary>
/// <param name="T">Replay time in seconds since the start of the recording.</param>
/// <param name="Material">Wood, stone or metal.</param>
/// <param name="Count">Size of the stack. What does not fit into the stock of <see cref="PlayerStats.MaxMaterials"/> is counted too.</param>
public readonly record struct MaterialPickup(float T, BuildMaterial Material, int Count);
