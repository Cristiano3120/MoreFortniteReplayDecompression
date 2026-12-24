using Unreal.Core;
using Unreal.Core.Contracts;
using Unreal.Core.Models;

namespace FortniteReplayReader.Models.NetFieldExports;

/// <summary>
/// The <c>DataList</c> of an item: a replicated array of instanced structs (stack size, loaded ammo, durability, level, ...).
/// It replaced plain fields such as <c>Count</c>. An update only contains the changed elements, so a missing value means "unchanged".
/// Only the stack size is decoded.
/// </summary>
public class FortItemDataList : IProperty, IResolvable
{
    private const string StackSizeStruct = "ItemComponentData_StackSize";

    // Struct types are net guids and only get their name in Resolve, so the first int32 of every struct is kept until then.
    private readonly List<(uint Type, int Value)> _values = [];

    /// <summary>Number of items in the stack, <c>null</c> if this update does not contain it.</summary>
    public int? StackSize { get; private set; }

    /// <summary>
    /// IntPacked array length, then per element: IntPacked index + 1 (0 = end of the array) and its fields: IntPacked handle + 1
    /// (0 = end of the element), IntPacked size in bits, payload = 1 bit "valid", IntPacked net guid of the struct type, struct data.
    /// </summary>
    public void Serialize(NetBitReader reader)
    {
        reader.ReadIntPacked();

        while (!reader.IsError && !reader.AtEnd() && reader.ReadIntPacked() != 0)
        {
            while (!reader.IsError && !reader.AtEnd() && reader.ReadIntPacked() != 0)
            {
                var size = reader.ReadIntPacked();
                if (reader.IsError || size > reader.GetBitsLeft())
                {
                    return;
                }

                var end = reader.Position + (int)size;
                if (size > 0 && reader.ReadBit())
                {
                    var type = reader.ReadIntPacked();
                    if (end - reader.Position >= 32)
                    {
                        _values.Add((type, reader.ReadInt32()));
                    }
                }

                if (reader.IsError || reader.Position > end)
                {
                    return;
                }

                reader.SkipBits(end - reader.Position);
            }
        }
    }

    public void Resolve(NetGuidCache cache)
    {
        foreach (var (type, value) in _values)
        {
            if (cache.TryGetPathName(type, out var name) && name.EndsWith(StackSizeStruct, StringComparison.Ordinal))
            {
                StackSize = value;
            }
        }

        _values.Clear();
    }
}
