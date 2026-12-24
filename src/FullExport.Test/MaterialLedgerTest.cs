using MoreFortniteReplayDecompression.Players;
using Xunit;

namespace MoreFortniteReplayDecompression.Test;

/// <summary>The calculated materials of the replay owner (<see cref="PlayerStats.MaterialStock"/>).</summary>
public class MaterialLedgerTest
{
    private static MaterialPickup Wood(float t, int count) => new(t, BuildMaterial.Wood, count);

    private static PlayerStats Player(MaterialPickup[] pickups, MaterialPickup[]? drops = null, float[]? builds = null, float? death = null)
    {
        PlayerStats player = new();
        player.RawMaterialPickups.AddRange(pickups);
        player.RawMaterialDrops.AddRange(drops ?? []);
        player.RawBuilds.AddRange((builds ?? []).Select(t => new BuildEvent(t, BuildMaterial.Wood, "Solid", null)));
        if (death is { } t)
        {
            player.RawDeaths.Add(new EliminationEvent { T = t });
        }

        player.Finish(new FinishContext(10, 2000, [], []));
        return player;
    }

    [Fact]
    public void PickupsMinusBuildsAndDrops()
    {
        PlayerStats player = Player([Wood(5, 99), Wood(20, 50)], [Wood(40, 15)], [30]);

        Assert.Equal(50, player.MaterialsPickedUp.Wood); // the pickup before the match start does not count
        Assert.Null(player.MaterialsAt(5));
        Assert.Equal(0, player.MaterialsAt(15)!.Value.Wood);
        Assert.Equal(50, player.MaterialsAt(25)!.Value.Wood);
        Assert.Equal(40, player.MaterialsAt(35)!.Value.Wood);
        Assert.Equal(25, player.MaterialsAt(45)!.Value.Wood);
    }

    [Fact]
    public void StockIsLimited()
    {
        PlayerStats player = Player([Wood(20, 400), Wood(30, 400)], [Wood(30.1f, 300)]);

        Assert.Equal(800, player.MaterialsPickedUp.Wood);
        Assert.Equal(PlayerStats.MaxMaterials, player.MaterialsAt(31)!.Value.Wood);
    }

    [Fact]
    public void DeathDropsEverything()
    {
        PlayerStats player = Player([Wood(20, 100), Wood(60, 30)], [Wood(50.2f, 100)], death: 50);

        Assert.Equal(100, player.MaterialsAt(49)!.Value.Wood);
        Assert.Equal(0, player.MaterialsAt(50.5f)!.Value.Wood);
        Assert.Equal(30, player.MaterialsAt(60)!.Value.Wood);
    }

    [Fact]
    public void WithoutPickupsTheStockIsUnknown()
    {
        PlayerStats player = Player([], builds: [30]);

        Assert.Empty(player.MaterialStock);
        Assert.Null(player.MaterialsAt(40));
    }
}
