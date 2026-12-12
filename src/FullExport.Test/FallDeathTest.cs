using MoreFortniteReplayDecompression.Players;
using Xunit;

namespace MoreFortniteReplayDecompression.Test;

/// <summary>Eliminations by fall damage (<see cref="PlayerStats.FallDeaths"/>, <see cref="PlayerStats.DiedToFallDamage"/>).</summary>
public class FallDeathTest
{
    private static PlayerStats Finish(params EliminationEvent[] deaths)
    {
        PlayerStats player = new();
        player.RawDeaths.AddRange(deaths);
        player.Finish(new FinishContext(0, 1000, [], []));
        return player;
    }

    private static EliminationEvent Death(float t, byte gunType, bool knock = false) => new() { T = t, GunType = gunType, IsKnock = knock };

    [Fact]
    public void EveryFallToDeathCounts()
    {
        // Fell to death, rebooted, fell to death again
        PlayerStats player = Finish(Death(100, PlayerStats.FallDamageGunType), Death(300, PlayerStats.FallDamageGunType));

        Assert.Equal(2, player.Deaths);
        Assert.Equal(2, player.FallDeaths);
        Assert.True(player.DiedToFallDamage);
    }

    [Fact]
    public void KnockedByAFallAndBledOutIsAFallDeath()
    {
        PlayerStats player = Finish(Death(100, PlayerStats.FallDamageGunType, knock: true), Death(120, PlayerStats.BleedOutGunType));

        Assert.Equal(1, player.FallDeaths);
        Assert.True(player.DiedToFallDamage);
    }

    [Fact]
    public void FallDeathBeforeARebootIsNotTheFinalDeath()
    {
        // Fell to death, rebooted, then eliminated with a shotgun (gun type 3)
        PlayerStats player = Finish(Death(100, PlayerStats.FallDamageGunType), Death(300, 3));

        Assert.Equal(1, player.FallDeaths);
        Assert.False(player.DiedToFallDamage);
    }
}
