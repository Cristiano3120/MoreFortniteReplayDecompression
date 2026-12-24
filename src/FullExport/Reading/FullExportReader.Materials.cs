using FortniteReplayReader.Models.NetFieldExports;
using MoreFortniteReplayDecompression.Players;
using MoreFortniteReplayDecompression.StronglyTypedIds;

namespace MoreFortniteReplayDecompression.Reading;

public sealed partial class FullExportReader
{
    /// <summary>A pickup actor. Updates only contain what changed, so the last known values are kept here.</summary>
    private sealed class PickupState
    {
        public float SpawnT;
        public BuildMaterial? Material;
        public int Count;
        public ChannelGuid? DroppedBy;
        public int DroppedCount;
        public ChannelGuid? TakenBy;
        public float TakenT;
        public int TakenCount;
    }

    // Keyed by the actor: the channel is opened again when a pickup comes back into view, but it must only count once.
    private readonly Dictionary<ChannelGuid, PickupState> _pickups = new();

    private static BuildMaterial? MaterialOfItem(string? item)
    {
        return item switch
        {
            null => null,
            _ when item.EndsWith("WoodItemData", StringComparison.Ordinal) => BuildMaterial.Wood,
            _ when item.EndsWith("StoneItemData", StringComparison.Ordinal) => BuildMaterial.Stone,
            _ when item.EndsWith("MetalItemData", StringComparison.Ordinal) => BuildMaterial.Metal,
            _ => null,
        };
    }

    private void TrackPickup(ChannelIndex channelIndex, FortPickup pickup)
    {
        if (!_settings.TrackMaterials || !_channelGuid.TryGetValue(channelIndex, out ChannelGuid guid))
        {
            return;
        }

        if (!_pickups.TryGetValue(guid, out PickupState? state))
        {
            state = new PickupState { SpawnT = CurrentTimeSeconds };
            _pickups[guid] = state;
        }

        state.Material ??= MaterialOfItem(pickup.ItemDefinition?.Name);
        state.Count = pickup.Count ?? state.Count;

        if (pickup.PawnWhoDroppedPickup is { } dropper && dropper != 0 && state.DroppedBy is null)
        {
            state.DroppedBy = new ChannelGuid(dropper);
            state.DroppedCount = state.Count;
        }

        if (pickup.PickupTarget is { } target && target != 0)
        {
            state.TakenBy = new ChannelGuid(target);
            state.TakenT = CurrentTimeSeconds;
            state.TakenCount = state.Count;
        }
    }

    /// <summary>Gives the material pickups to the replay owner. Pickups of other players are not complete in a client replay.</summary>
    private void AssignMaterials()
    {
        foreach (PlayerStats stats in _stats.Values)
        {
            stats.RawMaterialPickups.Clear();
            stats.RawMaterialDrops.Clear();
        }

        foreach (PickupState pickup in _pickups.Values)
        {
            if (pickup.Material is not { } material)
            {
                continue;
            }

            if (pickup.TakenBy is { } taker && PlayerOfPawn(taker) is { IsReplayOwner: true } owner)
            {
                owner.RawMaterialPickups.Add(new MaterialPickup(pickup.TakenT, material, pickup.TakenCount));
            }

            if (pickup.DroppedBy is { } dropper && PlayerOfPawn(dropper) is { IsReplayOwner: true } dropOwner)
            {
                dropOwner.RawMaterialDrops.Add(new MaterialPickup(pickup.SpawnT, material, pickup.DroppedCount));
            }
        }
    }
}
