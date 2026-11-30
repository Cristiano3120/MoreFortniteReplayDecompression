namespace Unreal.Encryption;

/// <summary>
/// Decompresses Oodle compressed replay data. The default implementation calls the native Oodle library
/// (<see cref="NativeOodle"/>); another implementation can be set with <see cref="Oodle.Use"/>.
/// Implementations must be thread safe: several replays are decompressed at the same time when they are read in parallel.
/// </summary>
public interface IOodleDecompressor
{
    /// <summary>
    /// Decompresses <paramref name="source"/> into <paramref name="destination"/>, whose length is the exact uncompressed size.
    /// Throws <see cref="InvalidDataException"/> if the data cannot be decompressed to that size.
    /// </summary>
    void Decompress(ReadOnlySpan<byte> source, Span<byte> destination);
}
