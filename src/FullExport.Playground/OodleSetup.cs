using System.Runtime.CompilerServices;
using OozSharp;

namespace MoreFortniteReplayDecompression;

/// <summary>
/// Sets up the Oodle decompressor before Main runs, so Program.cs needs no change: the native library from <c>OODLE_DLL</c>,
/// else the library the FCS weapon names tool downloaded, else the managed OozSharp decompressor.
/// </summary>
internal static class OodleSetup
{
    private static readonly string[] Candidates =
    [
        Environment.GetEnvironmentVariable("OODLE_DLL") ?? "",
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FCS", "WeaponNames", "oodle-data-shared.dll"),
    ];

    [ModuleInitializer]
    internal static void Initialize()
    {
        string? library = Candidates.FirstOrDefault(path => path.Length > 0 && File.Exists(path));
        if (library is not null)
        {
            OodleDecompressor.Initialize(library);
            Console.WriteLine($"Oodle: native library {library}");
        }
        else
        {
            OozSharpDecompressor.Use();
            Console.WriteLine("Oodle: OozSharp (no native library found)");
        }
    }
}
