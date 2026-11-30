/*
Part of MoreFortniteReplayDecompression.OozSharp, licensed under the GNU General Public License version 3 or later
(like the Kraken decompressor in this project, see Kraken.cs).
*/

using MoreFortniteReplayDecompression;
using OozSharp.Exceptions;
using Unreal.Encryption;

namespace OozSharp;

/// <summary>
/// Managed Oodle (Kraken) decompressor for <c>MoreFortniteReplayDecompression</c>, for programs that cannot use the native
/// Oodle library. Call <see cref="Use"/> once at the start instead of <see cref="OodleDecompressor.Initialize"/>.
/// Slower than the native library. This package is GPL-3.0: a program that ships it must follow the GPL.
/// </summary>
public sealed class OozSharpDecompressor : IOodleDecompressor
{
    private readonly Kraken _kraken = new();

    /// <summary>Uses OozSharp for all replays (<see cref="OodleDecompressor.Use"/>).</summary>
    public static void Use() => OodleDecompressor.Use(new OozSharpDecompressor());

    /// <inheritdoc />
    public void Decompress(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        // Kraken creates its decoder per call, so one instance can be used by several threads at the same time.
        try
        {
            _kraken.Decompress(source, destination);
        }
        catch (DecoderException ex)
        {
            throw new InvalidDataException($"OozSharp could not decompress the data to {destination.Length} bytes: {ex.Message}", ex);
        }
    }
}
