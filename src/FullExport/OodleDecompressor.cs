using Unreal.Encryption;

namespace MoreFortniteReplayDecompression;

/// <summary>
/// Fortnite replays are compressed with Oodle. The decompressor is not part of this package: call <see cref="Initialize"/>
/// once at the start of your program with the path of the native Oodle library, before reading any replay
/// (also before <see cref="Export.ReplayExporter.ReadMetadata(string)"/>, the metadata are in compressed data too).
/// <para>
/// Where to get the library: it ships with Unreal Engine, for example built from the engine's Oodle SDK by the community
/// project WorkingRobot/OodleUE (<c>oodle-data-shared.dll</c>), or the older <c>oo2core_9_win64.dll</c>, which has the same
/// <c>OodleLZ_Decompress</c> export. On Linux use the matching <c>.so</c>. Oodle belongs to Epic Games (RAD Game Tools);
/// using and distributing it falls under Epic's terms (Unreal Engine EULA), so check them before you ship the library with
/// your program.
/// </para>
/// <para>
/// Without a native library, the separate package <c>MoreFortniteReplayDecompression.OozSharp</c> (GPL-3.0) provides a
/// managed decompressor that plugs in through <see cref="Use"/>.
/// </para>
/// </summary>
public static class OodleDecompressor
{
    /// <summary>
    /// Loads the native Oodle library from <paramref name="dllPath"/> and uses it for all replays. Calling it again with the
    /// same path does nothing; another path replaces the library. Throws <see cref="FileNotFoundException"/> if the file is
    /// missing and <see cref="EntryPointNotFoundException"/> if it has no <c>OodleLZ_Decompress</c> export.
    /// </summary>
    public static void Initialize(string dllPath) => Oodle.UseNativeLibrary(dllPath);

    /// <summary><c>true</c> once <see cref="Initialize"/> or <see cref="Use"/> was called.</summary>
    public static bool IsInitialized => Oodle.IsInitialized;

    /// <summary>
    /// Uses another decompressor instead of the native library, for example the one of the
    /// <c>MoreFortniteReplayDecompression.OozSharp</c> package. It must be thread safe.
    /// </summary>
    public static void Use(IOodleDecompressor decompressor) => Oodle.Use(decompressor);

    /// <summary>Throws the error that tells what to do when nothing was initialized, before any work is done.</summary>
    internal static void EnsureInitialized()
    {
        if (!Oodle.IsInitialized)
        {
            throw new InvalidOperationException("Oodle is not initialized: call OodleDecompressor.Initialize(dllPath) first.");
        }
    }
}
