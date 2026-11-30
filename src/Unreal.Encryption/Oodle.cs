namespace Unreal.Encryption;

/// <summary>
/// Decompression of replay data. Nothing is set by default: call <see cref="UseNativeLibrary"/> with the path of the native
/// Oodle library (or <see cref="Use"/> with another decompressor) before reading a replay.
/// see https://github.com/EpicGames/UnrealEngine/blob/release/Engine/Plugins/Runtime/PacketHandlers/CompressionComponents/Oodle/Source/OodleHandlerComponent/Private/OodleUtils.cpp
/// </summary>
public static class Oodle
{
    private static readonly object Sync = new();
    private static volatile IOodleDecompressor? decompressor;

    /// <summary>The decompressor in use, <c>null</c> if none was set yet.</summary>
    public static IOodleDecompressor? Decompressor => decompressor;

    /// <summary><c>true</c> once a decompressor was set.</summary>
    public static bool IsInitialized => decompressor is not null;

    /// <summary>
    /// Uses the native Oodle library at <paramref name="libraryPath"/>. Calling it again with the same library does nothing.
    /// </summary>
    public static void UseNativeLibrary(string libraryPath)
    {
        string fullPath = Path.GetFullPath(libraryPath);
        lock (Sync)
        {
            if (decompressor is NativeOodle native && string.Equals(native.LibraryPath, fullPath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            decompressor = new NativeOodle(fullPath);
        }
    }

    /// <summary>Uses <paramref name="oodleDecompressor"/> for all following reads.</summary>
    public static void Use(IOodleDecompressor oodleDecompressor)
    {
        ArgumentNullException.ThrowIfNull(oodleDecompressor);
        decompressor = oodleDecompressor;
    }

    /// <summary>
    /// see https://github.com/EpicGames/UnrealEngine/blob/70bc980c6361d9a7d23f6d23ffe322a2d6ef16fb/Engine/Plugins/Runtime/PacketHandlers/CompressionComponents/Oodle/Source/OodleHandlerComponent/Private/OodleUtils.cpp#L14
    /// </summary>
    public static ReadOnlyMemory<byte> DecompressReplayData(ReadOnlySpan<byte> buffer, int uncompressedSize)
    {
        byte[] result = new byte[uncompressedSize];
        DecompressReplayData(buffer, result);
        return result;
    }

    /// <summary>Decompresses into <paramref name="destination"/> (exactly the uncompressed size), so the caller can reuse the buffer.</summary>
    public static void DecompressReplayData(ReadOnlySpan<byte> buffer, Span<byte> destination)
    {
        IOodleDecompressor current = decompressor
            ?? throw new InvalidOperationException("Oodle is not initialized: call OodleDecompressor.Initialize(dllPath) first.");
        current.Decompress(buffer, destination);
    }
}
