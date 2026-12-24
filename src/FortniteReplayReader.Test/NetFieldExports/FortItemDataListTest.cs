using FortniteReplayReader.Models.NetFieldExports;
using Unreal.Core;
using Unreal.Core.Models;
using Xunit;

namespace FortniteReplayReader.Test.NetFieldExports;

public class FortItemDataListTest
{
    private const uint StackSizeGuid = 200;
    private const uint LevelGuid = 5;

    [Fact]
    public void StackSizeIsReadFromTheMatchingStruct()
    {
        BitWriter writer = new();
        writer.Packed(2);                        // array length
        writer.Element(1, LevelGuid, 7);
        writer.Element(2, StackSizeGuid, 30, 0); // the stack size struct has 32 more bits after the count
        writer.Packed(0);                        // end of the array

        FortItemDataList list = Read(writer);

        Assert.Equal(30, list.StackSize);
        Assert.Equal(30, new FortPickup { DataList = list }.Count);
    }

    [Fact]
    public void MissingStackSizeMeansUnchanged()
    {
        BitWriter writer = new();
        writer.Packed(2);
        writer.Element(1, LevelGuid, 7);
        writer.Packed(0);

        FortItemDataList list = Read(writer);

        Assert.Null(list.StackSize);
        Assert.Null(new FortPickup { DataList = list }.Count);
    }

    [Fact]
    public void CutOffDataIsIgnored()
    {
        BitWriter writer = new();
        writer.Packed(1);
        writer.Packed(1);
        writer.Packed(1);
        writer.Packed(5000); // more bits than there are

        Assert.Null(Read(writer).StackSize);
    }

    [Fact]
    public void CountOfOlderReplaysIsKept()
    {
        Assert.Equal(12, new FortPickup { Count = 12 }.Count);
    }

    private static FortItemDataList Read(BitWriter writer)
    {
        NetGuidCache cache = new();
        cache.NetGuidToPathName[StackSizeGuid] = "ItemComponentData_StackSize";
        cache.NetGuidToPathName[LevelGuid] = "FortItemComponentData_Level";

        FortItemDataList list = new();
        list.Serialize(new NetBitReader(writer.ToArray(), writer.Count));
        list.Resolve(cache);
        return list;
    }

    private sealed class BitWriter
    {
        private readonly List<bool> _bits = [];

        public int Count => _bits.Count;

        public void Bits(uint value, int count)
        {
            for (int i = 0; i < count; i++)
            {
                _bits.Add(((value >> i) & 1) != 0);
            }
        }

        public void Packed(uint value)
        {
            do
            {
                uint next = value >> 7;
                Bits(((value & 0x7F) << 1) | (next != 0 ? 1u : 0u), 8);
                value = next;
            }
            while (value != 0);
        }

        public void Element(uint index, uint type, params uint[] data)
        {
            BitWriter payload = new();
            payload.Bits(1, 1);
            payload.Packed(type);
            foreach (uint value in data)
            {
                payload.Bits(value, 32);
            }

            Packed(index);
            Packed(1);
            Packed((uint)payload.Count);
            _bits.AddRange(payload._bits);
            Packed(0);
        }

        public byte[] ToArray()
        {
            byte[] bytes = new byte[(_bits.Count + 7) / 8];
            for (int i = 0; i < _bits.Count; i++)
            {
                if (_bits[i])
                {
                    bytes[i / 8] |= (byte)(1 << (i % 8));
                }
            }

            return bytes;
        }
    }
}
