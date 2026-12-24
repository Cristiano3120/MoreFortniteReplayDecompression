namespace MoreFortniteReplayDecompression.Players;

/// <summary>The materials a player had from replay time <paramref name="T"/> on. A new sample is only added when the amount changes.</summary>
/// <param name="T">Replay time in seconds since the start of the recording.</param>
/// <param name="Stock">The calculated stock.</param>
public readonly record struct MaterialSample(float T, Materials Stock);
