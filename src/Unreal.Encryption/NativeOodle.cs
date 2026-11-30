using System.Runtime.InteropServices;

namespace Unreal.Encryption;

/// <summary>
/// Decompresses with the native Oodle library (<c>OodleLZ_Decompress</c>), for example <c>oodle-data-shared.dll</c> or
/// <c>oo2core_9_win64.dll</c> on Windows. The library is not part of this package: Oodle belongs to Epic Games (RAD Game Tools)
/// and its use falls under Epic's terms (Unreal Engine EULA).
/// </summary>
public sealed unsafe class NativeOodle : IOodleDecompressor
{
    // SINTa OodleLZ_Decompress(const void* compBuf, SINTa compBufSize, void* rawBuf, SINTa rawLen,
    //     OodleLZ_FuzzSafe fuzzSafe, OodleLZ_CheckCRC checkCRC, OodleLZ_Verbosity verbosity,
    //     void* decBufBase, SINTa decBufSize, OodleDecompressCallback* fpCallback, void* callbackUserData,
    //     void* decoderMemory, SINTa decoderMemorySize, OodleLZ_Decode_ThreadPhase threadPhase)
    // SINTa is pointer sized, the enums are 32 bit ints.
    private readonly delegate* unmanaged<byte*, nint, byte*, nint, int, int, int, void*, nint, void*, void*, void*, nint, int, nint> _decompress;

    private const int FuzzSafeYes = 1;
    private const int CheckCrcNo = 0;
    private const int VerbosityNone = 0;
    private const int ThreadPhaseUnthreaded = 3;

    /// <summary>Full path of the loaded library.</summary>
    public string LibraryPath { get; }

    /// <summary>
    /// Loads the native Oodle library from <paramref name="libraryPath"/>.
    /// Throws <see cref="FileNotFoundException"/> if the file does not exist and <see cref="EntryPointNotFoundException"/>
    /// if it has no <c>OodleLZ_Decompress</c> export.
    /// </summary>
    public NativeOodle(string libraryPath)
    {
        LibraryPath = Path.GetFullPath(libraryPath);
        if (!File.Exists(LibraryPath))
        {
            throw new FileNotFoundException($"Oodle library not found: {LibraryPath}", LibraryPath);
        }

        // The library stays loaded for the lifetime of the process, like any other native dependency.
        nint handle = NativeLibrary.Load(LibraryPath);
        if (!NativeLibrary.TryGetExport(handle, "OodleLZ_Decompress", out nint function))
        {
            NativeLibrary.Free(handle);
            throw new EntryPointNotFoundException($"{LibraryPath} has no OodleLZ_Decompress export, so it is no Oodle library.");
        }

        _decompress = (delegate* unmanaged<byte*, nint, byte*, nint, int, int, int, void*, nint, void*, void*, void*, nint, int, nint>)function;
    }

    /// <inheritdoc />
    public void Decompress(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        nint written;
        fixed (byte* src = source)
        fixed (byte* dst = destination)
        {
            // Without decoderMemory Oodle allocates its own scratch memory per call, so calls from several threads are safe.
            written = _decompress(src, source.Length, dst, destination.Length, FuzzSafeYes, CheckCrcNo, VerbosityNone,
                null, 0, null, null, null, 0, ThreadPhaseUnthreaded);
        }

        if (written != destination.Length)
        {
            throw new InvalidDataException(
                $"Oodle decompressed {written} instead of {destination.Length} bytes: the replay data is corrupt or {Path.GetFileName(LibraryPath)} is no matching Oodle library.");
        }
    }
}
