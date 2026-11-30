# MoreFortniteReplayDecompression.OozSharp

Optional managed Oodle (Kraken) decompressor for [MoreFortniteReplayDecompression](https://www.nuget.org/packages/MoreFortniteReplayDecompression).

Fortnite replays are compressed with Oodle. The main package uses the native Oodle library, whose path your program passes to
`OodleDecompressor.Initialize`. If you cannot use the native library, this package decompresses in pure C# instead:

```csharp
using OozSharp;

OozSharpDecompressor.Use(); // once at the start, instead of OodleDecompressor.Initialize(dllPath)

ReplayExport export = ReplayExporter.Read("your-amazing-fortnite.replay", ExportSettings.StatsOnly);
```

It is slower than the native library.

## License

**GPL-3.0-or-later.** The decompressor is a C# port (by SL-x-TnT) of [powzix/ooz](https://github.com/powzix/ooz),
Copyright (C) 2016 Powzix, which is licensed under the GNU General Public License version 3. A program that ships this
package must follow the GPL. The main package `MoreFortniteReplayDecompression` stays MIT and does not contain this code.
