using System.Diagnostics;

using MoreFortniteReplayDecompression.Export;
using MoreFortniteReplayDecompression.Players;

namespace MoreFortniteReplayDecompression;

internal class Program
{
    private const string Bergii = "Detect Bergii yh";
    private const string BergiiClientReplays = @"C:\Users\Cristiano\Desktop\FCS\MatchReplay\BergiiReplays\BergiiSkinCup";
    private const string BergiiServerReplays = @"C:\Users\Cristiano\Desktop\FCS\MatchReplay\BergiiReplays\BergiiSkinCupServerReplays";
    private const string ArtixClientReplays = @"C:\Users\Cristiano\Desktop\FCS\MatchReplay\ArtixReplays";
    private const string DemosFolder = @"C:\Users\Cristiano\AppData\Local\FortniteGame\Saved\Demos";

    public static void Main()
    {
        //außer für PlayerStats lass das so wie das gerade ist als property
        //Inventar: seit 43.00 nur noch /Script/ItemizationCoreRuntime.InventoryReplicator mit RootInventory, die Items selbst (und damit Mats im Inventar) sind nicht im Replay
        //Harvesting: ClientRemotePlayerDamagedResourceBuilding wird nicht aufgezeichnet, gefarmte Mats gibt es nur als Epic-Wert für den Replay-Owner

        //Benchmark(totalReplays: 11, maxParallelReplays: 16, settings: ExportSettings.StatsOnly, folders: BergiiClientReplays);
        ReadBergiiClientReplaysParallel(maxParallelReplays: 11, settings: ExportSettings.StatsOnly);
        //ReadBergiiClientReplays();
        //ReadBergiiServerReplays();
        //ReadBergiiServerReplaysParallel(maxParallelReplays: 11, keepResults: false, settings: ExportSettings.Full);
        Console.WriteLine();
    }

    /// <summary>Reads Bergii's client replays one after another.</summary>
    public static PlayerTotals ReadBergiiClientReplays(ExportSettings? settings = null)
        => ReadOneByOne(BergiiClientReplays, Bergii, settings);

    /// <summary>Reads Bergii's client replays in parallel with <see cref="ReplayExporter.ReadMany"/>.</summary>
    public static PlayerTotals ReadBergiiClientReplaysParallel(int maxParallelReplays = 4, bool keepResults = false, ExportSettings? settings = null)
        => ReadParallel(BergiiClientReplays, Bergii, maxParallelReplays, keepResults, settings);

    /// <summary>Reads the server replays of Bergii's matches one after another.</summary>
    public static PlayerTotals ReadBergiiServerReplays(ExportSettings? settings = null)
        => ReadOneByOne(BergiiServerReplays, Bergii, settings);

    /// <summary>Reads the server replays of Bergii's matches in parallel with <see cref="ReplayExporter.ReadMany"/>.</summary>
    public static PlayerTotals ReadBergiiServerReplaysParallel(int maxParallelReplays = 4, bool keepResults = false, ExportSettings? settings = null)
        => ReadParallel(BergiiServerReplays, Bergii, maxParallelReplays, keepResults, settings);

    /// <summary>
    /// Reads <paramref name="totalReplays"/> replays with <paramref name="maxParallelReplays"/> at the same time and prints how long it
    /// took and how much RAM it needed. The replays come from <paramref name="folders"/> (default: all test replay folders, 40 replays,
    /// largest first). If more replays are wanted than there are, the list starts again from the beginning, so 80 reads every replay twice.
    /// <paramref name="keepResults"/> = <c>false</c>: every replay is dropped right after it was read. <c>true</c>: all results stay in
    /// memory until the end (like <see cref="ParallelReadOptions.KeepResults"/>), and the RAM they still need at the end is printed.
    /// </summary>
    public static void Benchmark(int totalReplays = 40, int maxParallelReplays = 8, ExportSettings? settings = null, bool keepResults = false, params string[] folders)
    {
        settings ??= ExportSettings.StatsOnly;
        if (folders.Length == 0)
        {
            folders = [BergiiClientReplays, BergiiServerReplays, ArtixClientReplays, DemosFolder];
        }

        // Same file name in two folders (the server replays are also in Demos) only counts once
        List<string> available = folders
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.replay"))
            .DistinctBy(path => (Path.GetFileName(path), new FileInfo(path).Length))
            .ToList();

        if (available.Count == 0 || totalReplays <= 0)
        {
            Console.WriteLine("No replays to read");
            return;
        }

        List<string> replays = Enumerable.Range(0, totalReplays).Select(i => available[i % available.Count]).ToList();
        double totalMb = replays.Sum(path => new FileInfo(path).Length) / 1048576.0;

        Console.WriteLine($"Benchmark: {totalReplays} replays ({available.Count} different, {totalMb:F0} MB), {maxParallelReplays} at the same time, keep results: {keepResults}");
        Console.WriteLine($"Server GC: {System.Runtime.GCSettings.IsServerGC}, cores: {Environment.ProcessorCount}");

        // Warm-up: the first read of a process also compiles the code (about one second), which would distort the measurement
        ReplayExporter.Read(available[0], settings);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        using Process process = Process.GetCurrentProcess();
        process.Refresh();
        long startMemory = process.PrivateMemorySize64;
        long startLive = GC.GetTotalMemory(forceFullCollection: true);
        long peakMemory = startMemory;
        int[] gcBefore = [GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)];
        int failed = 0;
        TimeSpan readTime = TimeSpan.Zero;

        // Samples the RAM every 20 ms; the peak is the highest value seen
        using Timer sampler = new(_ =>
        {
            process.Refresh();
            long now = process.PrivateMemorySize64;
            long peak;
            while (now > (peak = Interlocked.Read(ref peakMemory)) && Interlocked.CompareExchange(ref peakMemory, now, peak) != peak)
            {
            }
        }, null, 0, 20);

        object sync = new();
        Stopwatch wall = Stopwatch.StartNew();
        List<ReplayReadResult> results = ReplayExporter.ReadMany(replays, settings, new ParallelReadOptions
        {
            MaxParallelReplays = maxParallelReplays,
            KeepResults = keepResults,
            OnReplayRead = result =>
            {
                lock (sync)
                {
                    readTime += result.Duration;
                    if (!result.Success)
                    {
                        failed++;
                        Console.WriteLine($"{Path.GetFileName(result.Path)} could not be read: {result.Error?.Message}");
                    }
                }
            },
        });
        wall.Stop();
        sampler.Dispose();

        double seconds = wall.Elapsed.TotalSeconds;
        Console.WriteLine($"Time:      {seconds:F2} s in total, {seconds * 1000 / totalReplays:F0} ms per replay, {totalReplays / seconds:F1} replays/s, {totalMb / seconds:F0} MB/s");
        Console.WriteLine($"Read time: {readTime.TotalSeconds:F1} s summed over all replays (average {readTime.TotalMilliseconds / totalReplays:F0} ms per replay while running in parallel)");
        Console.WriteLine($"RAM:       peak {Interlocked.Read(ref peakMemory) / 1048576.0:F0} MB private, {startMemory / 1048576.0:F0} MB before reading ({startLive / 1048576.0:F0} MB live objects)");
        Console.WriteLine($"GC:        gen0 {GC.CollectionCount(0) - gcBefore[0]}, gen1 {GC.CollectionCount(1) - gcBefore[1]}, gen2 {GC.CollectionCount(2) - gcBefore[2]}");
        if (failed > 0)
        {
            Console.WriteLine($"Failed:    {failed}");
        }

        // RAM at the end: "live" is what the objects still alive really need (all results with keepResults, else about nothing).
        // "Private" is what the process holds from Windows; the GC often keeps freed memory for later instead of giving it back.
        (long live, long privateBytes) = MemoryAfterFullCollect(process);
        int kept = results.Count(r => r.Export is not null);
        string perReplay = kept > 0 ? $", {(live - startLive) / 1048576.0 / kept:F1} MB per kept replay" : "";
        Console.WriteLine($"RAM end:   {live / 1048576.0:F0} MB live objects ({kept} results kept{perReplay}), {privateBytes / 1048576.0:F0} MB private");

        if (kept > 0)
        {
            // Clear the list itself: only setting the variable to a new list can leave the old one reachable until the method ends
            results.Clear();
            results.TrimExcess();
            (live, privateBytes) = MemoryAfterFullCollect(process);
            Console.WriteLine($"Released:  {live / 1048576.0:F0} MB live objects, {privateBytes / 1048576.0:F0} MB private after dropping the results");
        }
    }

    /// <summary>Full blocking and compacting collection (also of the large object heap), then live managed memory and private bytes.</summary>
    private static (long Live, long Private) MemoryAfterFullCollect(Process process)
    {
        System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);

        process.Refresh();
        return (GC.GetTotalMemory(forceFullCollection: false), process.PrivateMemorySize64);
    }

    /// <summary>Reads every replay in <paramref name="folder"/> one after another and prints the stats of <paramref name="player"/>.</summary>
    private static PlayerTotals ReadOneByOne(string folder, string player, ExportSettings? settings)
    {
        PlayerTotals totals = new(player);
        Stopwatch total = Stopwatch.StartNew();

        foreach (string path in Directory.EnumerateFiles(folder, "*.replay"))
        {
            Stopwatch one = Stopwatch.StartNew();
            ReplayExport export = ReplayExporter.Read(path, settings ?? ExportSettings.StatsOnly);
            totals.Add(path, export, one.Elapsed);
        }

        totals.Print(total.Elapsed);
        return totals;
    }

    /// <summary>Reads every replay in <paramref name="folder"/> in parallel and prints the stats of <paramref name="player"/>.</summary>
    private static PlayerTotals ReadParallel(string folder, string player, int maxParallelReplays, bool keepResults, ExportSettings? settings)
    {
        PlayerTotals totals = new(player);
        Stopwatch total = Stopwatch.StartNew();

        ReplayExporter.ReadMany(Directory.EnumerateFiles(folder, "*.replay"), settings ?? ExportSettings.StatsOnly, new ParallelReadOptions
        {
            MaxParallelReplays = maxParallelReplays,
            KeepResults = keepResults,
            OnReplayRead = result =>
            {
                // Called from several threads at once
                lock (totals)
                {
                    if (result.Export is { } export)
                    {
                        totals.Add(result.Path, export, result.Duration);
                    }
                    else
                    {
                        Console.WriteLine($"{Path.GetFileName(result.Path)} could not be read: {result.Error?.Message}");
                    }
                }
            },
        });

        totals.Print(total.Elapsed);
        return totals;
    }
}

/// <summary>Stats of one player summed up over several matches. <see cref="Add"/> also prints the stats of the single match.</summary>
internal sealed class PlayerTotals(string player)
{
    public string Player { get; } = player;
    public int Matches { get; private set; }

    /// <summary>Time all reads took together (more than the real time when reading in parallel).</summary>
    public TimeSpan ReadTime { get; private set; }

    public float Damage { get; private set; }
    public float KnockedDamage { get; private set; }
    public float DamageTaken { get; private set; }
    public float OverkillDamage { get; private set; }
    public float ProjectileDamage { get; private set; }
    public int Hits { get; private set; }
    public int DownedHits { get; private set; }
    public int Headshots { get; private set; }
    public int StructureHits { get; private set; }
    public uint Kills { get; private set; }
    public float HealthHealed { get; private set; }
    public float ShieldHealed { get; private set; }
    public float TimeAlive { get; private set; }
    public float TimeInStorm { get; private set; }
    public float StormDamage { get; private set; }
    public float Distance { get; private set; }
    public int Shots { get; private set; }
    public int AccuracyHits { get; private set; }
    public int Fights { get; private set; }
    public int FightsWon { get; private set; }
    public int FightsLost { get; private set; }
    public List<float> TimesToKnock { get; } = [];
    public List<float> TimesToKill { get; } = [];
    public Dictionary<string, (int Shots, int Hits)> WeaponShots { get; } = [];

    // Epic's own end-of-match stats of the replay owner (ground truth, only in client replays of that player)
    public int EpicMatches { get; private set; }
    public uint EpicEliminations { get; private set; }
    public uint EpicWeaponDamage { get; private set; }
    public uint EpicDamageToPlayers { get; private set; }
    public uint EpicDamageTaken { get; private set; }
    public uint EpicTraveled { get; private set; }

    /// <summary>Prints the stats of the player in this match and adds them to the totals.</summary>
    public void Add(string path, ReplayExport export, TimeSpan duration)
    {
        Matches++;
        ReadTime += duration;
        Console.WriteLine($"Match {Matches}: {Path.GetFileName(path)}");

        if (export.Players.FirstOrDefault(p => p.Name == Player) is not { } player)
        {
            Console.WriteLine($"{Player} is not in this replay\n");
            return;
        }

        PrintMatch(export, player, duration);

        Damage += player.DamageDealt;
        KnockedDamage += player.DamageDealtToDowned;
        DamageTaken += player.DamageTaken;
        OverkillDamage += player.OverkillDamage ?? 0;
        ProjectileDamage += player.ProjectileDamageDealt;
        Hits += player.Hits;
        DownedHits += player.DownedHits;
        Headshots += player.CriticalHits;
        StructureHits += player.StructureHits;
        Kills += player.Kills ?? 0;
        HealthHealed += player.HealthHealed;
        ShieldHealed += player.ShieldHealed;
        TimeAlive += player.TimeAlive;
        TimeInStorm += player.TimeInStorm;
        StormDamage += player.StormDamageTaken;
        Distance += player.DistanceTraveled;
        Shots += player.ShotsFired;
        AccuracyHits += player.AccuracyHits;
        Fights += player.Fights.Count;
        FightsWon += player.FightsWon;
        FightsLost += player.FightsLost;
        TimesToKnock.AddRange(player.Fights.Where(f => f.TimeToKnock is not null).Select(f => f.TimeToKnock!.Value));
        TimesToKill.AddRange(player.Fights.Where(f => f.TimeToKill is not null).Select(f => f.TimeToKill!.Value));

        foreach (WeaponShots weapon in player.WeaponShots)
        {
            (int shots, int hits) = WeaponShots.GetValueOrDefault(ShortName(weapon.Weapon));
            WeaponShots[ShortName(weapon.Weapon)] = (shots + weapon.ShotsFired, hits + weapon.Hits);
        }

        if (player.EpicMatchStats is { } epic)
        {
            EpicMatches++;
            EpicEliminations += epic.Eliminations;
            EpicWeaponDamage += epic.WeaponDamage;
            EpicDamageToPlayers += epic.DamageToPlayers;
            EpicDamageTaken += epic.DamageTaken;
            EpicTraveled += epic.TotalTraveled;
        }
    }

    private static void PrintMatch(ReplayExport export, PlayerStats player, TimeSpan duration)
    {
        Console.WriteLine($"Battle Bus start t: {export.MatchStartTime ?? -1}\n");
        Console.WriteLine($"Kills: {player.Kills}, Knocks: {player.Knocks}, Placement: {player.Placement}\n");
        Console.WriteLine($"ID: {player.EpicId}");
        Console.WriteLine($"Pre round dmg: {player.PreMatchDamageDealt}");
        Console.WriteLine($"Round dmg: {player.DamageDealt}");
        Console.WriteLine($"Knocked dmg: {player.DamageDealtToDowned} ({player.DownedHits} hits)\n");
        Console.WriteLine($"FinalHealth: H: {player.FinalHealth ?? 0}, S: {player.FinalShield ?? 0}");
        Console.WriteLine($"Healed: H: {player.HealthHealed}, S: {player.ShieldHealed}");
        Console.WriteLine($"Storm: {player.TimeInStorm:F0}s, {player.StormDamageTaken:F0} dmg");
        Console.WriteLine($"Supply drops: {string.Join(", ", player.SupplyDropDistances.Select(d => $"{d.Meters:F0}m"))}");

        if (player.EpicMatchStats is { } epic)
        {
            Console.WriteLine($"Epic: elims {epic.Eliminations}, dmg {epic.WeaponDamage} + {epic.OtherDamage} other, taken {epic.DamageTaken}");
        }

        Console.WriteLine($"\nShots: {player.ShotsFired}, accuracy {player.Accuracy:P1} ({player.AccuracyHits} hits)" +
            (player.EpicAccuracy is { } epicAccuracy ? $" | Epic {epicAccuracy:P1} (counts shotgun pellets)" : ""));
        foreach (WeaponShots weapon in player.WeaponShots)
        {
            Console.WriteLine($"   {ShortName(weapon.Weapon),-40} {weapon.ShotsFired,4} shots {weapon.Hits,3} hits {weapon.Accuracy,7:P1}");
        }

        Console.WriteLine($"\nFights: {player.Fights.Count} (won {player.FightsWon}, lost {player.FightsLost})");
        Console.WriteLine($"Time to knock: avg {Seconds(player.AverageTimeToKnock)}, fastest {Seconds(player.FastestTimeToKnock)}");
        Console.WriteLine($"Time to kill:  avg {Seconds(player.AverageTimeToKill)}, fastest {Seconds(player.FastestTimeToKill)}");
        foreach (FightEvent fight in player.Fights.Where(f => f.Outcome != FightOutcome.Open))
        {
            Console.WriteLine($"   {fight.Start,6:F0}s {(fight.IsEndgame ? "endgame " : "")}vs {fight.Opponent.Name,-20} {fight.Outcome,-4} " +
                $"{fight.Duration,5:F1}s, dealt {fight.DamageDealt,4:F0} taken {fight.DamageTaken,4:F0}" +
                (fight.TimeToKnock is { } ttk ? $", time to knock {ttk:F1}s" : "") +
                (fight.TimeToKill is { } ttkill ? $", time to kill {ttkill:F1}s" : ""));
        }

        Console.WriteLine($"Time: {duration.TotalSeconds}s\n");
    }

    /// <summary>Prints the totals over all matches (ours | Epic, Epic only for client replays of the player).</summary>
    public void Print(TimeSpan realTime)
    {
        bool epic = EpicMatches > 0;
        string Epic(object value) => epic ? $" | {value}" : "";

        Console.WriteLine($"Final Stats for {Player} over {Matches} matches{(epic ? " (ours | Epic)" : "")}:\n");
        Console.WriteLine($"Kills: {Kills}{Epic(EpicEliminations)}");
        Console.WriteLine($"Projectile Dmg: {ProjectileDamage}");
        Console.WriteLine($"Dmg without everything: {Damage - OverkillDamage - KnockedDamage}");
        Console.WriteLine($"Dmg: {Damage} | Ohne Overkill: {Damage - OverkillDamage}{Epic($"{EpicWeaponDamage} weapon, {EpicDamageToPlayers} total")}");
        Console.WriteLine($"Dmg without knocked: {Damage - KnockedDamage}");
        Console.WriteLine($"Dmg Taken: {DamageTaken}{Epic($"{EpicDamageTaken} (Epic includes storm and fall damage)")}");
        Console.WriteLine($"Overkill Dmg: {OverkillDamage}");
        Console.WriteLine($"Hits: {Hits} ({DownedHits} on downed players)");
        Console.WriteLine($"Headshots: {Headshots}");
        Console.WriteLine($"StructureHits: {StructureHits}");
        Console.WriteLine($"Healed: H: {HealthHealed}, S: {ShieldHealed}");
        Console.WriteLine($"Time Alive: {TimeSpan.FromSeconds(TimeAlive):hh\\:mm\\:ss}");
        Console.WriteLine($"Storm: {TimeInStorm:F0}s, {StormDamage:F0} dmg");
        Console.WriteLine($"Distance: {Distance:F0}m{Epic($"{EpicTraveled / 100}m")}");
        Console.WriteLine($"Shots: {Shots}, accuracy {(Shots > 0 ? (float)AccuracyHits / Shots : 0):P1} ({AccuracyHits} hits)");
        foreach ((string weapon, (int shots, int hits)) in WeaponShots.OrderByDescending(w => w.Value.Shots))
        {
            Console.WriteLine($"   {weapon,-40} {shots,5} shots {hits,4} hits {(shots > 0 ? (float)hits / shots : 0),7:P1}");
        }

        Console.WriteLine($"Fights: {Fights} (won {FightsWon}, lost {FightsLost})");
        Console.WriteLine($"Time to knock: avg {(TimesToKnock.Count > 0 ? TimesToKnock.Average() : 0):F1}s, " +
            $"median {Median(TimesToKnock):F1}s, fastest {(TimesToKnock.Count > 0 ? TimesToKnock.Min() : 0):F1}s ({TimesToKnock.Count} knocks)");
        Console.WriteLine($"Time to kill:  avg {(TimesToKill.Count > 0 ? TimesToKill.Average() : 0):F1}s, " +
            $"median {Median(TimesToKill):F1}s, fastest {(TimesToKill.Count > 0 ? TimesToKill.Min() : 0):F1}s ({TimesToKill.Count} kills)");
        Console.WriteLine();
        Console.WriteLine($"Read time of all {Matches} matches added up: {ReadTime.TotalSeconds:F1}s");
        Console.WriteLine($"Real time: {realTime.TotalSeconds:F1}s");
        Console.WriteLine();
    }

    /// <summary>Weapon class without path and suffix: /Game/.../B_Assault_Flintlock.B_Assault_Flintlock_C -> B_Assault_Flintlock</summary>
    private static string ShortName(string weapon)
    {
        string name = weapon.Split('/').Last().Split('.').Last();
        return name.EndsWith("_C", StringComparison.Ordinal) ? name[..^2] : name;
    }

    /// <summary>"7.3s", or "-" if there is no value (no knock or kill in the match).</summary>
    private static string Seconds(float? value) => value is { } v ? $"{v:F1}s" : "-";

    private static float Median(List<float> values)
    {
        if (values.Count == 0)
        {
            return 0;
        }

        List<float> sorted = [.. values.Order()];
        return sorted[sorted.Count / 2];
    }
}
