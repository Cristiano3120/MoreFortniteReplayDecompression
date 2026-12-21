# Player stats for the tracker (MoreFortniteReplayDecompression)

Handover for implementing a post-match stats screen with the NuGet package `MoreFortniteReplayDecompression` (version 2.0.1 or newer).
Everything here was checked against real tournament replays with the package's current code.

## 1. Reading a replay

```powershell
dotnet add package MoreFortniteReplayDecompression
```

```csharp
using MoreFortniteReplayDecompression.Export;
using MoreFortniteReplayDecompression.Players;

ReplayExport export = ReplayExporter.Read(@"C:\path\to\match.replay", ExportSettings.StatsOnly);
```

- `ExportSettings.StatsOnly` turns on every stat below and skips the timeline (fast, little memory). Do **not** use
  `new ExportSettings()`: every switch is **off** by default there.
- If you build your own settings, these switches are needed for this document:
  `TrackHits` (damage, hits, fights), `TrackShots` (shots, accuracy), `TrackPositions` (time in storm),
  `TrackHealth` (overkill). Example: `ExportSettings.StatsOnly with { TrackBuilds = false }`.
- All times are **seconds** (`float`). Stats only count from the battle bus on (`export.MatchStartTime`).

## 2. Getting the players

| What | Code | Type |
|---|---|---|
| All real players (no bots) | `export.Players` | `List<PlayerStats>` |
| Bots | `export.Bots` | `List<PlayerStats>` |
| One player by name (case-insensitive) | `export.Player("Name")` | `PlayerStats?` |
| Player who recorded the replay | `export.ReplayOwner` | `PlayerStats?` |
| Teammates of a player (without the player) | `player.Teammates` | `List<PlayerStats>` |
| Team number | `player.TeamIndex` | `int?` |

### Stats for the whole team

```csharp
PlayerStats me = export.Player("Detect Bergii yh")!;
List<PlayerStats> team = [me, .. me.Teammates];   // Teammates does not contain the player itself

// Same result through the team number:
List<PlayerStats> sameTeam = export.Players.Where(p => p.TeamIndex == me.TeamIndex).ToList();

// All teams of the match, best placement first:
var teams = export.Players
    .GroupBy(p => p.TeamIndex)
    .OrderBy(g => g.First().Placement ?? int.MaxValue)
    .ToList();
```

## 3. Properties of `PlayerStats`

Namespace `MoreFortniteReplayDecompression.Players`. "Computed" means there is no property, use the given expression.

### Player and placement

| Stat | Property | Type | Note |
|---|---|---|---|
| Name | `Name` | `string?` | display name |
| Epic account id | `EpicId` | `string?` | stable id, better than the name for storing |
| Is bot | `IsBot` | `bool` | |
| Recorded the replay | `IsReplayOwner` | `bool` | |
| Placement | `Placement` | `int?` | 1 = win, same for the whole team |
| Team | `TeamIndex` | `int?` | |

### Eliminations, deaths, K/D

| Stat | Property | Type | Note |
|---|---|---|---|
| Kills (use this) | `Eliminations` | `int` | eliminations credited to the player (Fortnite's rule: the knocker gets it). Also counts eliminations credited after the player died (a teammate finishes their knock) |
| Kills like Epic shows them | `EliminationsBeforeDeath` | `int` | only until the player's own elimination; matches Epic's end-of-match screen and tournament trackers |
| Different enemies eliminated | `UniqueEliminations` | `int` | a rebooted enemy counts once |
| Kills (server value) | `Kills` | `uint?` | from the game state, can be `null` (seen for players with 0 kills); prefer `Eliminations` |
| Knocks | `Knocks` | `int` | enemies knocked down |
| Assists | `Assists` | `int` | enemies this player damaged in the 15 s before they were knocked, credited to someone else |
| Deaths | `Deaths` | `int` | more than 1 after a reboot |
| Eliminated? | `IsEliminated` | `bool` | `false` = survived to the end |
| Time of the final elimination | `DeathTime` | `float?` | replay seconds, `null` if survived |
| K/D | computed | `float` | `p.Eliminations / (float)Math.Max(1, p.Deaths)` (a winner has 0 deaths, so divide by at least 1) |

### Damage

| Stat | Property | Type | Note |
|---|---|---|---|
| Damage dealt (incl. overkill) | `DamageDealt` | `float` | to enemy players, full weapon damage per hit, so the hit that knocks/eliminates counts fully (overkill included). Includes damage to knocked players. Epic counts the same way |
| Damage taken | `DamageTaken` | `float` | |
| Damage ratio (incl. overkill) | computed | `float?` | `p.DamageTaken > 0 ? p.DamageDealt / p.DamageTaken : null` |
| Damage dealt without overkill | `DamageDealtWithoutOverkill` | `float?` | **server replays only**, `null` in normal (client) replays |
| Overkill | `OverkillDamage` | `float?` | **server replays only**, `null` in client replays |
| Damage to knocked players | `DamageDealtToDowned` | `float` | already part of `DamageDealt` |
| Damage without knocked players | `DamageDealtWithoutKnocked` | `float` | `DamageDealt - DamageDealtToDowned` |
| Damage per knock | computed | `float?` | `p.Knocks > 0 ? p.DamageDealt / p.Knocks : null` |
| Damage to builds | `DamageDealtToStructures` | `float` | not part of `DamageDealt` |
| Projectile damage (slingshot, launchers) | `ProjectileDamageDealt` | `float` | already part of `DamageDealt` |
| Hits | `Hits` | `int` | all hits on players |
| Headshots | `CriticalHits` | `int` | |

### Time

| Stat | Property | Type | Note |
|---|---|---|---|
| Time alive | `TimeAlive` | `float` | seconds from the battle bus to the death or the end |
| Time in storm | `TimeInStorm` | `float` | seconds outside the safe zone |
| Storm damage | `StormDamageTaken` | `float` | |

Format: `TimeSpan.FromSeconds(p.TimeAlive).ToString(@"mm\:ss")`.

### Fights and time to kill

| Stat | Property | Type | Note |
|---|---|---|---|
| All fights | `Fights` | `List<FightEvent>` | one entry per fight against one opponent |
| Fights won | `FightsWon` | `int` | the player knocked or eliminated the opponent |
| Fights lost | `FightsLost` | `int` | |
| Open fights (nobody went down) | computed | `int` | `p.Fights.Count - p.FightsWon - p.FightsLost` |
| Average time to knock | `AverageTimeToKnock` | `float?` | seconds, `null` without a knock |
| Fastest time to knock | `FastestTimeToKnock` | `float?` | 0 = the first hit knocked |
| Average time to kill | `AverageTimeToKill` | `float?` | seconds, includes finishing the knocked player |
| Fastest time to kill | `FastestTimeToKill` | `float?` | |

`FightEvent` (one fight, from the view of this player):

| Property | Type | Note |
|---|---|---|
| `Opponent` | `PlayerStats` | the other player |
| `Start`, `End` | `float` | replay seconds |
| `Duration` | `float` | seconds |
| `Outcome` | `FightOutcome` | `Won`, `Lost` or `Open` |
| `DamageDealt`, `DamageTaken` | `float` | in this fight |
| `HitsDealt`, `HitsTaken` | `int` | |
| `KnockedOpponent`, `EliminatedOpponent`, `WasKnocked`, `WasEliminated` | `bool` | |
| `TimeToKnock` | `float?` | from the player's first hit to the knock, `null` if no knock |
| `TimeToKill` | `float?` | from the player's first hit to the elimination, `null` if no elimination |
| `IsEndgame` | `bool` | fight in zone 5 or later |

### Shots and accuracy (overall)

| Stat | Property | Type | Note |
|---|---|---|---|
| Shots fired | `ShotsFired` | `int` | one per bullet/shell/projectile, a shotgun shot counts once |
| Hits that go with the shots | `AccuracyHits` | `int` | use this together with `ShotsFired` (leaves out pickaxe hits) |
| Accuracy | `Accuracy` | `float?` | 0..1 (`AccuracyHits / ShotsFired`), `null` without shots; show with `:P1` |
| Epic's accuracy | `EpicAccuracy` | `float?` | only for the replay owner; Epic counts every shotgun pellet, so it differs |

### Per weapon

Shots, hits and accuracy per weapon come from `WeaponShots`, the damage per weapon is computed from the single hits
(`DamageDealtEvents`). Both use the same weapon name, so they can be joined by it.

| Stat | Property | Type | Note |
|---|---|---|---|
| Per weapon shots/hits | `WeaponShots` | `List<WeaponShots>` | most shots first |
| `WeaponShots.Weapon` | | `string` | weapon class, e.g. `B_Shotgun_Break_Flintlock_C` |
| `WeaponShots.ShotsFired` | | `int` | |
| `WeaponShots.Hits` | | `int` | |
| `WeaponShots.Accuracy` | | `float?` | 0..1, can be above 1 when one shot hits several players |
| Every hit | `DamageDealtEvents` | `List<HitEvent>` | `HitEvent.Weapon` (`string?`), `HitEvent.Amount` (`float`), `HitEvent.IsCritical` (`bool`) |
| Damage per weapon | computed | `float` | see code below |
| Item of a hit's weapon | `HitEvent.WeaponItem` | `string?` | exact item incl. rarity, e.g. `WID_Shotgun_Break_Flintlock_Athena_SR` |
| Rarity of a hit's weapon | `HitEvent.WeaponRarity` | `ItemRarity?` | `Common`, `Uncommon`, `Rare`, `Epic`, `Legendary`, `Mythic`, `Exotic` |
| Per weapon split by item | `WeaponShots.Items` | `List<WeaponItemShots>` | `Item` (`string`), `Rarity` (`ItemRarity?`), `ShotsFired`, `Hits`, `Accuracy` |

Display names: the replay has no names like "Break Action Shotgun", only ids. Use the item id for your own name table:
`ItemIds.BaseId(hit.WeaponItem)` gives `WID_Shotgun_Break_Flintlock_Athena` for every rarity of that weapon, and
`ItemIds.RarityOf(...)` / `WeaponRarity` gives the rarity for the color. The item needs `TrackWeaponItems` (on in `StatsOnly`,
needs package version 2.1.0 or newer). The `ShortWeaponName` helper below only shortens the class name.

## 4. Complete example (compiled and run against real replays)

```csharp
using MoreFortniteReplayDecompression.Export;
using MoreFortniteReplayDecompression.Players;

public sealed record WeaponStat(string Weapon, int ShotsFired, int Hits, float? Accuracy, float Damage, int Headshots);

public sealed record TrackerStats(
    string? Name,
    string? EpicId,
    int? Placement,
    int Eliminations,
    int EliminationsBeforeDeath,
    int Knocks,
    int Assists,
    int Deaths,
    float KillDeathRatio,
    float DamageDealt,            // incl. overkill
    float DamageTaken,
    float? DamageRatio,           // incl. overkill
    float? DamageDealtWithoutOverkill, // server replays only
    float DamageDealtToKnocked,
    float? DamagePerKnock,        // incl. overkill
    int Hits,
    int Headshots,
    float TimeAlive,
    float TimeInStorm,
    int Fights,
    int FightsWon,
    int FightsLost,
    float? AverageTimeToKnock,
    float? FastestTimeToKnock,
    float? AverageTimeToKill,
    float? FastestTimeToKill,
    int ShotsFired,
    int AccuracyHits,
    float? Accuracy,
    List<WeaponStat> Weapons);

public static class TrackerStatsBuilder
{
    public static TrackerStats From(PlayerStats p)
    {
        // Damage and headshots per weapon from the single hits
        Dictionary<string, (float Damage, int Headshots)> damage = p.DamageDealtEvents
            .Where(h => h.Weapon is not null)
            .GroupBy(h => h.Weapon!)
            .ToDictionary(g => g.Key, g => (g.Sum(h => h.Amount), g.Count(h => h.IsCritical)));

        List<WeaponStat> weapons = p.WeaponShots
            .Select(w =>
            {
                (float Damage, int Headshots) d = damage.GetValueOrDefault(w.Weapon);
                return new WeaponStat(ShortWeaponName(w.Weapon), w.ShotsFired, w.Hits, w.Accuracy, d.Damage, d.Headshots);
            })
            .ToList();

        // Weapons with damage but no shots (pickaxe, thrown items, ...)
        foreach ((string weapon, (float Damage, int Headshots) d) in damage)
        {
            if (!p.WeaponShots.Any(w => w.Weapon == weapon))
            {
                weapons.Add(new WeaponStat(ShortWeaponName(weapon), 0, 0, null, d.Damage, d.Headshots));
            }
        }

        return new TrackerStats(
            Name: p.Name,
            EpicId: p.EpicId,
            Placement: p.Placement,
            Eliminations: p.Eliminations,
            EliminationsBeforeDeath: p.EliminationsBeforeDeath,
            Knocks: p.Knocks,
            Assists: p.Assists,
            Deaths: p.Deaths,
            KillDeathRatio: p.Eliminations / (float)Math.Max(1, p.Deaths),
            DamageDealt: p.DamageDealt,
            DamageTaken: p.DamageTaken,
            DamageRatio: p.DamageTaken > 0 ? p.DamageDealt / p.DamageTaken : null,
            DamageDealtWithoutOverkill: p.DamageDealtWithoutOverkill,
            DamageDealtToKnocked: p.DamageDealtToDowned,
            DamagePerKnock: p.Knocks > 0 ? p.DamageDealt / p.Knocks : null,
            Hits: p.Hits,
            Headshots: p.CriticalHits,
            TimeAlive: p.TimeAlive,
            TimeInStorm: p.TimeInStorm,
            Fights: p.Fights.Count,
            FightsWon: p.FightsWon,
            FightsLost: p.FightsLost,
            AverageTimeToKnock: p.AverageTimeToKnock,
            FastestTimeToKnock: p.FastestTimeToKnock,
            AverageTimeToKill: p.AverageTimeToKill,
            FastestTimeToKill: p.FastestTimeToKill,
            ShotsFired: p.ShotsFired,
            AccuracyHits: p.AccuracyHits,
            Accuracy: p.Accuracy,
            Weapons: weapons.OrderByDescending(w => w.Damage).ToList());
    }

    /// <summary>Stats of the player and all teammates, the player first.</summary>
    public static List<TrackerStats> ForTeam(ReplayExport export, string playerName)
    {
        PlayerStats? player = export.Player(playerName);
        if (player is null)
        {
            return [];
        }

        return [From(player), .. player.Teammates.Select(From)];
    }

    /// <summary>/Game/.../B_Shotgun_Break_Flintlock.B_Shotgun_Break_Flintlock_C -> B_Shotgun_Break_Flintlock</summary>
    public static string ShortWeaponName(string weapon)
    {
        string name = weapon.Split('/').Last().Split('.').Last();
        return name.EndsWith("_C", StringComparison.Ordinal) ? name[..^2] : name;
    }
}
```

Usage:

```csharp
ReplayExport export = ReplayExporter.Read(path, ExportSettings.StatsOnly);

foreach (TrackerStats s in TrackerStatsBuilder.ForTeam(export, "Detect Bergii yh"))
{
    Console.WriteLine($"{s.Name}: #{s.Placement}, {s.Eliminations} elims, K/D {s.KillDeathRatio:F2}, {s.DamageDealt:F0} damage (ratio {s.DamageRatio:F2}), accuracy {s.Accuracy:P1}");
    foreach (WeaponStat w in s.Weapons)
    {
        Console.WriteLine($"    {w.Weapon}: {w.Damage:F0} damage, {w.ShotsFired} shots, {w.Hits} hits, {w.Accuracy:P1}");
    }
}
```

Example output (tournament match, client replay):

```
Detect Bergii yh: #1, 25 elims, K/D 25,00, 5399 damage (ratio 5,16), accuracy 21,5 %
    B_Shotgun_Break_Flintlock: 3500 damage, 39 shots, 32 hits, 82,1 %
    B_Assault_Flintlock: 1143 damage, 379 shots, 54 hits, 14,2 %
    B_Delilah_Slingshot_HarmlessThrift: 756 damage, 15 shots, 7 hits, 46,7 %
PTH Fragger: #1, 4 elims, K/D 4,00, 2324 damage (ratio 2,36), accuracy 11,5 %
    ...
```

## 5. Things to know

- **Client vs server replay.** A normal replay (recorded by a player) is a *client* replay. It has complete data for the player
  who recorded it and the players near them, but no health of other players, so overkill (`OverkillDamage`,
  `DamageDealtWithoutOverkill`) is `null` there. A *server* replay has everyone. `export.Metadata.IsServerReplay` tells which one it is.
- **Nullable values** (`float?`, `int?`) mean "not known" or "did not happen" (no knock -> no time to knock). Show them as "-".
- **Eliminations vs Epic.** `EliminationsBeforeDeath` matches Epic's end-of-match screen; `Eliminations` also counts eliminations
  credited after the player died. Choose one and label it.
- **Accuracy vs Epic.** `Accuracy` counts a shotgun shot once, Epic counts every pellet, so Epic's value is different.
- **Many replays at once:** use `ReplayExporter.ReadMany(paths, ExportSettings.StatsOnly, new ParallelReadOptions { KeepResults = false, OnReplayRead = ... })`
  and turn on `<ServerGarbageCollection>true</ServerGarbageCollection>` in the app's .csproj (about twice as fast).
