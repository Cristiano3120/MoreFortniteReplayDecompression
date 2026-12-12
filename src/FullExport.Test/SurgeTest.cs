using MoreFortniteReplayDecompression.Players;
using Xunit;

namespace MoreFortniteReplayDecompression.Test;

/// <summary>Storm surge damage (<see cref="PlayerStats.SurgeHits"/>, <see cref="PlayerStats.SurgeDamageTaken"/>).</summary>
public class SurgeTest
{
    [Fact]
    public void SurgeTicksAddUpHealthAndShield()
    {
        PlayerStats player = new();
        player.RawSurgeHits.Add(new SurgeHitEvent(5, 0, 25));      // before the match start: not counted
        player.RawSurgeHits.Add(new SurgeHitEvent(1000, 0, 25));
        player.RawSurgeHits.Add(new SurgeHitEvent(1005, 23.8f, 1.2f));
        player.Finish(new FinishContext(10, 2000, [], []));

        Assert.Equal(2, player.SurgeHits);
        Assert.Equal(50, player.SurgeDamageTaken, 3);
        Assert.Equal(25, player.SurgeDamageEvents[1].Amount, 3);
    }
}
