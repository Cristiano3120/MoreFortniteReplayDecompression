using OozSharp;
using Xunit;

namespace Unreal.Encryption.Test;

/// <summary>
/// Decompression of real replay chunks. The native tests need the native Oodle library: set <c>OODLE_DLL</c> to its path,
/// otherwise they are skipped (CI has no library). The decompressors are used directly, not through the static
/// <see cref="Oodle"/>, so parallel tests do not change each other's settings.
/// </summary>
public class OodleDecompressTest
{
    private const string OodleVariable = "OODLE_DLL";

    public static TheoryData<string, int> Chunks => new()
    {
        { @"CompressedChunk/compressed-chunk-0.dump", 405273 },
        { @"CompressedChunk/compressed-chunk-1.dump", 393295 },
    };

    private static NativeOodle Native()
    {
        string? path = Environment.GetEnvironmentVariable(OodleVariable);
        Assert.SkipWhen(string.IsNullOrWhiteSpace(path), $"{OodleVariable} is not set");
        return new NativeOodle(path!);
    }

    private static byte[] Decompress(IOodleDecompressor decompressor, string file, int size)
    {
        byte[] result = new byte[size];
        decompressor.Decompress(File.ReadAllBytes(file), result);
        return result;
    }

    [Theory]
    [MemberData(nameof(Chunks))]
    public void NativeMatchesOozSharp(string file, int size)
    {
        byte[] native = Decompress(Native(), file, size);
        byte[] managed = Decompress(new OozSharpDecompressor(), file, size);

        Assert.Equal(managed, native);
    }

    [Theory]
    [MemberData(nameof(Chunks))]
    public void NativeThrowsOnWrongSize(string file, int size)
    {
        NativeOodle native = Native();
        Assert.Throws<InvalidDataException>(() => Decompress(native, file, size - 100000));
    }

    [Fact]
    public void NativeNeedsAnOodleLibrary()
    {
        Assert.Throws<FileNotFoundException>(() => new NativeOodle(Path.Combine(AppContext.BaseDirectory, "does-not-exist.dll")));

        // Any native library without the export: the test's own runtime is not native, so use one that every OS has
        string? notOodle = OperatingSystem.IsWindows() ? Path.Combine(Environment.SystemDirectory, "kernel32.dll") : null;
        Assert.SkipWhen(notOodle is null, "only checked on Windows");
        Assert.Throws<EntryPointNotFoundException>(() => new NativeOodle(notOodle!));
    }

    [Theory]
    [MemberData(nameof(Chunks))]
    public void OozSharpDecompresses(string file, int size)
    {
        Assert.Equal(size, Decompress(new OozSharpDecompressor(), file, size).Length);
    }

    [Theory]
    [MemberData(nameof(Chunks))]
    public void OozSharpThrowsOnWrongSize(string file, int size)
    {
        Assert.Throws<InvalidDataException>(() => Decompress(new OozSharpDecompressor(), file, size - 100000));
    }
}
