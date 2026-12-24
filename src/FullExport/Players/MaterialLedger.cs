namespace MoreFortniteReplayDecompression.Players;

/// <summary>
/// Calculates how many materials a player had. The replay does not contain the inventory, but for the replay owner it has every pickup
/// that flew to them, every stack they dropped and every piece they built. Two moments are certain and correct the sum: a stack that
/// falls back right after a pickup means the stock is full, and a death drops everything.
/// </summary>
internal static class MaterialLedger
{
    /// <summary>A drop this close after a pickup of the same material is the part that did not fit.</summary>
    private const float OverflowSeconds = 0.35f;

    /// <summary>Drops from this long before until <see cref="DeathDropSeconds"/> after a death are the dropped inventory.</summary>
    private const float BeforeDeathSeconds = 0.3f;
    private const float DeathDropSeconds = 1.5f;

    private enum Change
    {
        Death,
        Pickup,
        Drop,
        Build,
    }

    public static List<MaterialSample> Calculate(IEnumerable<MaterialPickup> pickups, IEnumerable<MaterialPickup> drops, IEnumerable<BuildEvent> builds,
        IReadOnlyList<float> deaths, float start)
    {
        List<(float T, Change Change, BuildMaterial Material, int Count)> changes =
        [
            .. deaths.Select(t => (t - BeforeDeathSeconds, Change.Death, default(BuildMaterial), 0)),
            .. pickups.Select(p => (p.T, Change.Pickup, p.Material, p.Count)),
            .. drops.Where(d => !deaths.Any(t => d.T >= t - BeforeDeathSeconds && d.T < t + DeathDropSeconds)).Select(d => (d.T, Change.Drop, d.Material, d.Count)),
            .. builds.Select(b => (b.T, Change.Build, b.Material, PlayerStats.MaterialsPerBuild)),
        ];

        int[] stock = new int[3];
        float[] lastPickup = [float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity];
        List<MaterialSample> samples = [new(start, new Materials())];

        foreach ((float t, Change change, BuildMaterial material, int count) in changes.Where(c => c.T >= start).OrderBy(c => c.T).ThenBy(c => c.Change))
        {
            int m = (int)material;
            switch (change)
            {
                case Change.Death:
                    Array.Clear(stock);
                    break;
                case Change.Pickup:
                    stock[m] = Math.Min(PlayerStats.MaxMaterials, stock[m] + count);
                    lastPickup[m] = t;
                    break;
                case Change.Drop when t - lastPickup[m] < OverflowSeconds:
                    stock[m] = PlayerStats.MaxMaterials;
                    break;
                default:
                    stock[m] = Math.Max(0, stock[m] - count);
                    break;
            }

            Materials now = new(stock[(int)BuildMaterial.Wood], stock[(int)BuildMaterial.Stone], stock[(int)BuildMaterial.Metal]);
            if (samples[^1].T == t)
            {
                samples[^1] = new MaterialSample(t, now);
            }
            else if (samples[^1].Stock != now)
            {
                samples.Add(new MaterialSample(t, now));
            }
        }

        return samples;
    }
}
