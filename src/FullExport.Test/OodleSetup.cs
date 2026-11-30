using System.Runtime.CompilerServices;
using OozSharp;

namespace MoreFortniteReplayDecompression.Test;

/// <summary>
/// Reading a replay needs an Oodle decompressor. Uses the native library from <c>OODLE_DLL</c> if it is set, otherwise the
/// managed OozSharp decompressor, so the tests also run without the library (CI).
/// </summary>
internal static class OodleSetup
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        string? path = Environment.GetEnvironmentVariable("OODLE_DLL");
        if (!string.IsNullOrWhiteSpace(path))
        {
            OodleDecompressor.Initialize(path);
        }
        else
        {
            OozSharpDecompressor.Use();
        }
    }
}
