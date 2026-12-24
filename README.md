[![chat](https://img.shields.io/badge/chat-on%20discord-7289DA?logo=discord&logoColor=white)](https://discord.gg/TTZV6a8F3F)
 # MoreFortniteReplayDecompression

C# parser for your Fortnite replays, with **detailed stats for every player**.

This is a fork of [Shiqan/FortniteReplayDecompressor](https://github.com/Shiqan/FortniteReplayDecompressor).
The original library reads the replay file. This fork adds a layer on top of it (`FullExport`) that turns the raw replay data
into easy to use stats per player.

## Features

- **Damage and hits:** damage dealt and taken, hits, headshots, shield hits, damage to knocked players, damage to builds, every single hit with weapon and location
- **Damage details:** overkill, projectile damage (slingshot, launchers), damage during knock protection, team and self damage, damage before the battle bus
- **Fights:** every fight against an opponent with duration, damage and outcome, time to knock and time to kill
- **Shots and accuracy:** shots fired per weapon (also slingshots and launchers), hits per weapon, accuracy
- **Eliminations:** knocks, eliminations, assists, deaths, time alive, every elimination with time and players
- **Health:** health and shield over time, final health, health and shield healed, knocked intervals
- **Building:** every piece a player built, materials used per type (wood, stone, metal)
- **Editing:** every edit with its duration, confirmed and cancelled edits, edit accuracy, time spent editing
- **Revives and reboots:** who revived and rebooted whom, how often a player was revived or rebooted
- **Movement:** positions over time, distance traveled, time in the storm, storm damage, time in the air, fall damage, storm surge, optional speed, rotation and states (crouched, sprinting, skydiving, ...)
- **Weapons and team:** every weapon a player held, teammates, bots
- **Epic's own stats:** the end-of-match stats Epic shows the player who recorded the replay
- **Tournament points:** points of a team with the rules of the tournament, eliminations per player, points while alive and solo clutch points
- **Match:** storm phases, supply drops and how far each player was away from them
- **Metadata:** match start, length, tournament and playlist in a few milliseconds without reading the whole replay
- **Timeline:** every update of the replay as typed objects, if you need more than the stats
- **Many replays:** read replays in parallel, with or without keeping them in memory
- **Settings:** turn on only the data you need to read replays faster

## Getting Started

.NET 10.0 or .NET 11.0 is required.

Install the [NuGet package](https://www.nuget.org/packages/MoreFortniteReplayDecompression):

```powershell
dotnet add package MoreFortniteReplayDecompression
```

Read a replay:

```csharp
using MoreFortniteReplayDecompression;
using MoreFortniteReplayDecompression.Export;
using MoreFortniteReplayDecompression.Players;

OodleDecompressor.Initialize(@"C:\path\to\oodle-data-shared.dll"); // once at the start, see Oodle below

ReplayExport export = ReplayExporter.Read("your-amazing-fortnite.replay", ExportSettings.StatsOnly);

foreach (PlayerStats player in export.Players)
{
    Console.WriteLine($"#{player.Placement} {player.Name}: {player.Eliminations} elims, {player.DamageDealt:F0} damage");
}
```

`ExportSettings.StatsOnly` reads all player stats. See [Settings](#settings) for reading only what you need.

All times in the stats are **replay time in seconds** (`T`, `Start`, `DeathTime`, ...), counted from the start of the recording.
`export.MatchStartTime` is the replay time of the battle bus. Stats like damage, hits and eliminations only count from there on;
everything before it (the starter island) is in the `PreMatch...` values.

### Oodle

Fortnite replays are compressed with Oodle, and the decompressor is **not part of this package**: your program loads the
native Oodle library once at the start, before reading any replay (also before `ReadMetadata`, the metadata are compressed too):

```csharp
OodleDecompressor.Initialize(@"C:\path\to\oodle-data-shared.dll");
```

- **Where to get it:** the library comes with Unreal Engine. The community project WorkingRobot/OodleUE builds it from the
  engine's Oodle SDK (`oodle-data-shared.dll`); the older `oo2core_9_win64.dll` has the same `OodleLZ_Decompress` function and
  works too. On Linux use the matching `.so`.
- **License:** Oodle belongs to Epic Games (RAD Game Tools). Using and shipping it falls under Epic's terms (Unreal Engine EULA),
  so check them before you put the library into your program's download.
- Without it every read throws `InvalidOperationException: Oodle is not initialized: call OodleDecompressor.Initialize(dllPath) first.`
  A wrong file throws `FileNotFoundException` or `EntryPointNotFoundException` right away in `Initialize`.
- The native library is used by several threads at once when you read replays in parallel; that is safe.

**Without a native library:** the separate package
[MoreFortniteReplayDecompression.OozSharp](https://www.nuget.org/packages/MoreFortniteReplayDecompression.OozSharp)
decompresses in pure C#. It is **GPL-3.0** (a port of powzix/ooz), so a program that ships it must follow the GPL; that is why
it is not part of this MIT package.

```powershell
dotnet add package MoreFortniteReplayDecompression.OozSharp
```

```csharp
OozSharp.OozSharpDecompressor.Use(); // instead of OodleDecompressor.Initialize(...)
```

Both decompress byte for byte the same and read equally fast (decompression is only a few percent of the read time).

## Examples

### Stats of one player

```csharp
PlayerStats? player = export.Player("Some Player");

Console.WriteLine($"Eliminations: {player.Eliminations}");
Console.WriteLine($"Assists:      {player.Assists}");
Console.WriteLine($"Knocks:       {player.Knocks}");
Console.WriteLine($"Damage dealt: {player.DamageDealt:F0}");
Console.WriteLine($"Damage taken: {player.DamageTaken:F0}");
Console.WriteLine($"Headshots:    {player.CriticalHits}");
Console.WriteLine($"Time alive:   {TimeSpan.FromSeconds(player.TimeAlive).ToString(@"mm\:ss")}");
Console.WriteLine($"Distance:     {player.DistanceTraveled:F0} m");
```

The player who recorded the replay is `export.ReplayOwner`. Bots are not in `export.Players` but in `export.Bots`.

### Shots and accuracy

```csharp
Console.WriteLine($"Shots fired: {player.ShotsFired}, accuracy {player.Accuracy:P1}");

foreach (WeaponShots weapon in player.WeaponShots)
{
    Console.WriteLine($"{weapon.Weapon}: {weapon.ShotsFired} shots, {weapon.Hits} hits ({weapon.Accuracy:P1})");
}
```

Every weapon also has its exact item with rarity (`WID_Shotgun_Break_Flintlock_Athena_SR` = legendary), so you can split by rarity:

```csharp
foreach (WeaponShots weapon in player.WeaponShots)
{
    foreach (WeaponItemShots item in weapon.Items)
    {
        Console.WriteLine($"{item.Item} ({item.Rarity}): {item.ShotsFired} shots, {item.Hits} hits ({item.Accuracy:P1})");
    }
}

// Damage per item, from the single hits
foreach (var group in player.DamageDealtEvents.GroupBy(h => h.WeaponItem))
{
    Console.WriteLine($"{group.Key}: {group.Sum(h => h.Amount):F0} damage");
}
```

The replay has no display names like "Pump Shotgun", only these ids. `ItemIds.BaseId(item)` removes the rarity
(`WID_Shotgun_Break_Flintlock_Athena`), which makes it a good key for your own table of display names.

One shot is one bullet, shell or projectile: a shotgun shot counts once. Epic's own accuracy (`player.EpicAccuracy`, only for the
player who recorded the replay) counts every shotgun pellet instead, so the two values differ when shotguns were used.

### Fights and time to kill

```csharp
Console.WriteLine($"Fights won: {player.FightsWon}, lost: {player.FightsLost}");
Console.WriteLine($"Time to knock: {player.AverageTimeToKnock:F1} s (fastest {player.FastestTimeToKnock:F1} s)");
Console.WriteLine($"Time to kill:  {player.AverageTimeToKill:F1} s (fastest {player.FastestTimeToKill:F1} s)");

foreach (FightEvent fight in player.Fights)
{
    Console.WriteLine($"{fight.Start:F0}s vs {fight.Opponent.Name}: {fight.Duration:F1} s, {fight.Outcome}, time to knock {fight.TimeToKnock:F1} s");
    Console.WriteLine($"    dealt {fight.DamageDealt:F0} in {fight.HitsDealt} hits, took {fight.DamageTaken:F0} in {fight.HitsTaken} hits");
}
```

The replay has no fights, so they are built from the hits between two players. A fight ends when one of them is eliminated,
when they were more than 100 m apart for over 30 s, or after 3 minutes without a hit. From zone 5 on everybody is close
together, so there a fight already ends after 30 s without a hit (`fight.IsEndgame`). Time to knock and time to kill are
counted from the player's own first hit in the fight.

### Eliminations, assists and deaths

```csharp
foreach (EliminationEvent elimination in player.EliminationEvents)
{
    string kind = elimination.IsKnock ? "knocked" : "eliminated";
    Console.WriteLine($"{elimination.T:F0}s: {kind} {elimination.Eliminated?.Name}");
}

foreach (EliminationEvent assist in player.AssistEvents)
{
    Console.WriteLine($"{assist.T:F0}s: assist, {assist.Eliminated?.Name} eliminated by {assist.CreditedTo?.Name}");
}

if (player.IsEliminated)
{
    EliminationEvent death = player.DeathEvents[^1];
    Console.WriteLine($"Eliminated at {player.DeathTime:F0}s by {death.CreditedTo?.Name}, placement #{player.Placement}");
}
```

`Eliminator` is the player named in the kill feed, `CreditedTo` is the player who gets the elimination: when a knocked
player is finished by someone else, Fortnite gives it to the player who knocked them.

### Damage in detail

```csharp
Console.WriteLine($"Damage dealt:            {player.DamageDealt:F0}");
Console.WriteLine($"  without overkill:      {player.DamageDealtWithoutOverkill:F0}"); // damage beyond the victim's health and shield
Console.WriteLine($"  to knocked players:    {player.DamageDealtToDowned:F0}");
Console.WriteLine($"  without knocked:       {player.DamageDealtWithoutKnocked:F0}");
Console.WriteLine($"  with projectiles:      {player.ProjectileDamageDealt:F0} in {player.ProjectileHits} hits");
Console.WriteLine($"  to teammates and self: {player.DamageDealtToTeammates:F0} / {player.DamageDealtToSelf:F0}");
Console.WriteLine($"Damage to builds:        {player.DamageDealtToStructures:F0} in {player.StructureHits} hits");
Console.WriteLine($"Before the battle bus:   {player.PreMatchDamageDealt:F0}");
```

Damage amounts are the full weapon damage, also on the hit that knocks or eliminates (Epic counts it the same way).
Overkill needs the health of the victim, so it is only known in server replays and for hits on the player who recorded the replay
(`null` otherwise).

### Every hit

```csharp
foreach (HitEvent hit in player.DamageDealtEvents)
{
    string flags = (hit.IsCritical ? " head" : "") + (hit.IsShield ? " shield" : "") + (hit.IsFatal ? " fatal" : "");
    Console.WriteLine($"{hit.T:F1}s: {hit.Amount:F0} damage to {hit.Victim?.Name} with {hit.Weapon}{flags}");
}

// The 5 biggest hits the player took
foreach (HitEvent hit in player.DamageTakenEvents.OrderByDescending(h => h.Amount).Take(5))
{
    Console.WriteLine($"{hit.Amount:F0} from {hit.Attacker?.Name} with {hit.Weapon}");
}
```

### Health at the end and over time

```csharp
Console.WriteLine($"Final health: {player.FinalHealth}, final shield: {player.FinalShield}");
Console.WriteLine($"Healed: {player.HealthHealed:F0} health, {player.ShieldHealed:F0} shield");

foreach (HealthSample sample in player.HealthTimeline)
{
    Console.WriteLine($"{sample.T:F1}s: {sample.Health} hp, {sample.Shield} shield");
}

foreach (DownedInterval downed in player.DownedIntervals)
{
    Console.WriteLine($"Knocked from {downed.Start:F0}s to {downed.End:F0}s");
}
```

A client replay only contains the health of the player who recorded it. Server replays have the health of everyone.

### Building and materials

```csharp
Materials used = player.MaterialsUsed;
Console.WriteLine($"Wood: {used.Wood}, Stone: {used.Stone}, Metal: {used.Metal}, Total: {used.Total}");

// Materials used until a point in time (replay time in seconds)
Materials firstFiveMinutes = player.MaterialsUsedUntil((export.MatchStartTime ?? 0) + 300);

foreach (BuildEvent build in player.Builds)
{
    Console.WriteLine($"{build.T:F1}s: {build.Material} {build.Piece}");
}
```

The replay does not name the builder. The pieces of the player who recorded the replay are recognized reliably (their client shows a
piece before the server confirms it). For everyone else a piece goes to the nearest teammate who held the building tool.

For the **player who recorded the replay** there are also the materials they picked up (looted and farmed) and had:

```csharp
Materials pickedUp = player.MaterialsPickedUp;
Materials? stock = player.MaterialsAt(t); // calculated: pickups - builds - drops, at most 500 each, 0 after a death

foreach (MaterialSample sample in player.MaterialStock)
{
    Console.WriteLine($"{sample.T:F1}s: {sample.Stock.Wood} / {sample.Stock.Stone} / {sample.Stock.Metal}");
}
```

The stock is not recorded, so it can be off. `MaterialsPickedUp` can be higher than Epic's `MaterialsGathered`, because pickups with a
full stock count completely.

### Editing

```csharp
Console.WriteLine($"Edits: {player.BuildsEdited}, confirmed {player.BuildsEditedSuccessfully} ({player.EditAccuracy:P0})");
Console.WriteLine($"Time editing: {player.EditTime:F1} s, average edit {player.AverageEditTime:F2} s");

foreach (EditEvent edit in player.Edits)
{
    Console.WriteLine($"{edit.T:F1}s: {edit.Duration:F2} s {(edit.Successful ? "confirmed" : "cancelled")}");
}
```

An edit lasts from taking the edit tool out until putting it away. It is confirmed if the piece really changed. A quick edit can
happen between two updates of the pawn, then only the confirmation is in the replay and the duration is unknown (`null`).
Holding an edit open (for example to peek) counts as editing time.

### Revives and reboots

```csharp
Console.WriteLine($"Revived others: {player.RevivedOthers}, got revived: {player.GotRevived}");
Console.WriteLine($"Rebooted others: {player.RebootedOthers}, got rebooted: {player.GotRebooted}");

foreach (ReviveEvent revive in player.RevivesGiven)
{
    Console.WriteLine($"{revive.T:F1}s: revived {revive.Revived.Name}");
}
```

The replay says when a knocked player got up and when a player came back at a reboot van, and who used the van. It does not name
the reviver: that is the teammate closest to the knocked player at that moment. This matched Epic's own revives of the player who
recorded the replay in every match checked.

### Positions, storm and supply drops

```csharp
using MoreFortniteReplayDecompression.Match;
using Unreal.Core.Models;

foreach (PositionSample sample in player.Positions)
{
    Console.WriteLine($"{sample.T:F0}s: {sample.Location}");
}

Console.WriteLine($"Time in storm: {player.TimeInStorm:F0} s, storm damage {player.StormDamageTaken:F0}");
Console.WriteLine($"Time in the air: {player.TimeInAir:F0} s, fall damage {player.FallDamageTaken:F0}, died to fall damage: {player.DiedToFallDamage} ({player.FallDeaths} times)");
Console.WriteLine($"Storm surge: {player.SurgeHits} hits, {player.SurgeDamageTaken:F0} damage");

foreach (StormPhase phase in export.StormPhases)
{
    Console.WriteLine($"Zone {phase.Index}: shrinks from {phase.StartT:F0}s to {phase.EndT:F0}s, radius {phase.FromRadius / 100:F0} m -> {phase.ToRadius / 100:F0} m");
}

// Safe zone at a point in time, and whether a location was in the storm then
float t = 900;
if (Storm.SafeZoneAt(export.StormPhases, t) is { } zone)
{
    Console.WriteLine($"Safe zone at {t}s: center {zone.Center}, radius {zone.Radius / 100:F0} m");
}

FVector? position = player.PositionAt(t);
bool inStorm = position is not null && Storm.IsInStorm(export.StormPhases, t, position);

foreach (SupplyDropDistance drop in player.SupplyDropDistances)
{
    Console.WriteLine($"Supply drop at {drop.Drop.SpawnT:F0}s was {drop.Meters:F0} m away");
}
```

Positions are in centimeters like in the game; distances like `DistanceTraveled` and `Meters` are in meters.
By default one position per second is stored (`ExportSettings.PositionInterval`, 0 = every update).

### Speed, rotation and states

Off by default because it stores a lot. Turn it on with `TrackMovementDetails`:

```csharp
ReplayExport export = ReplayExporter.Read("your-amazing-fortnite.replay", ExportSettings.StatsOnly with { TrackMovementDetails = true });

foreach (MovementSample sample in export.Player("Some Player")!.Movement)
{
    if (sample.Has(MovementFlags.Crouched) || sample.Has(MovementFlags.Skydiving))
    {
        Console.WriteLine($"{sample.T:F0}s: {sample.Speed:F1} m/s, flags {sample.Flags}");
    }
}
```

### Questions about a point in time

```csharp
float t = 600; // replay time in seconds

FVector? position = player.PositionAt(t); // using Unreal.Core.Models;
bool knocked = player.IsDowned(t);
Materials usedSoFar = player.MaterialsUsedUntil(t);
```

### Weapons and teammates

```csharp
foreach (WeaponChange change in player.EquippedWeapons)
{
    Console.WriteLine($"{change.T:F1}s: took out {change.Weapon}");
}

Console.WriteLine($"Team {player.TeamIndex}: {string.Join(", ", player.Teammates.Select(m => m.Name))}");

foreach (PlayerStats bot in export.Bots)
{
    Console.WriteLine($"Bot {bot.Name}: {bot.DamageTaken:F0} damage taken");
}
```

### Epic's own stats

Client replays contain the end-of-match stats Epic shows the player who recorded the replay:

```csharp
if (export.ReplayOwner?.EpicMatchStats is { } epic)
{
    Console.WriteLine($"Epic: {epic.Eliminations} elims, {epic.DamageToPlayers} damage, {epic.Accuracy:P1} accuracy");
    Console.WriteLine($"Materials gathered: {epic.MaterialsGathered}, used: {epic.MaterialsUsed}, traveled: {epic.TotalTraveled}");
}
```

### Tournament points

The replay has no points, only placements and eliminations. Pass the rules of the tournament and get the points of the team
(the replay owner's team by default, or the team of any player):

```csharp
ScoringRules rules = new()
{
    PlacementPoints = [60, 50, 45, 40, 35, 30, 27, 24, 21, 18, 15, 12, 9, 6, 3], // 1st, 2nd, ... place
    PointsPerElimination = 1,
};

TeamScore team = export.ScoreTeam(rules)!;
Console.WriteLine($"Place {team.Placement}: {team.PlacementPoints} + {team.EliminationPoints} = {team.Points} points");

foreach (PlayerScore player in team.Players)
{
    Console.WriteLine($"{player.Player.Name}: {player.EliminationPoints} elimination points, {player.AlivePoints} points while alive, " +
        $"{player.SoloClutchPoints} solo clutch points");
}
```

Solo clutch points are what a player got while being the only one of the team still standing (the others eliminated or knocked):
the placement points of every team that went out meanwhile and the player's own eliminations meanwhile
(`PlayerScore.SoloClutchEvents` lists them). Client replays are enough: they know the placement of the own team and of every
team that went out before it. Checked on 8 squad cup matches against the team's official 288 points.

Some tournaments cap the eliminations, for example 2 points for each of the first 10. Give the points per elimination as a
list instead (`EliminationPoints = [2, 2, 2, 2, 2, 2, 2, 2, 2, 2]`): the team's eliminations are numbered in time order and
the ones after the list give 0 points, also in the points per player, while alive and as solo clutch.

Points while alive (`AlivePoints`) are the placement points the team got while the player was alive (knocked counts as alive,
a reboot makes the player alive again) plus the player's eliminations while alive. A player who survives to the end gets all
placement points of the team.

### Only the metadata

When, how long, which playlist and whether it was a tournament. Only the start of the replay is read, so this takes a few
milliseconds instead of seconds (about 2 to 10 ms per replay when several replays are read, even for a 130 MB server replay; the very first read of a program takes longer).

```csharp
ReplayMetadata metadata = ReplayExporter.ReadMetadata("your-amazing-fortnite.replay");

Console.WriteLine($"Match started: {metadata.MatchStartedUtc} UTC, length {metadata.Length}");
Console.WriteLine($"Tournament:    {metadata.TournamentCodeName}"); // e.g. tournament_epicgames_s43_onepiecezorocup_eu
Console.WriteLine($"Playlist:      {metadata.Playlist}");
Console.WriteLine($"Server replay: {metadata.IsServerReplay}, version {metadata.FortniteVersion}");
```

The same values are in `export.Metadata` after a normal read. `ExportSettings.Metadata` does the same through `ReplayExporter.Read`.
The metadata come from the first compressed chunks, so `ReadMetadata` needs [Oodle](#oodle) too.

Use it to pick replays before reading them fully:

```csharp
List<string> tournamentReplays = Directory.EnumerateFiles("replays", "*.replay")
    .Where(path => ReplayExporter.ReadMetadata(path).IsTournament)
    .ToList();
```

### Settings

Every switch is off by default, so you only pay for what you turn on. Switched off data is not parsed at all.

```csharp
ExportSettings settings = new()
{
    TrackHits = true,      // damage and hits
    TrackPositions = true, // positions, storm and distance
};

ReplayExport export = ReplayExporter.Read("your-amazing-fortnite.replay", settings);
```

`ExportSettings.StatsOnly` turns on all stats but no timeline. `ExportSettings.Full` also collects the full timeline
(`CollectTimeline`), which is the biggest cost. Start from one of them and change single switches with `with`:

```csharp
ExportSettings settings = ExportSettings.StatsOnly with { TrackBuilds = false };
```

| Setting | What it reads |
|---|---|
| `TrackHits` | damage, hits, fights, fall damage and storm surge (overkill also needs `TrackHealth`) |
| `TrackHealth` | health and shield over time, healing (storm damage also needs `TrackPositions`) |
| `TrackShots` | shots fired and accuracy |
| `TrackPositions` | positions, distance traveled, time in storm, supply drop distances, time in the air, the reviver of a revive |
| `TrackMovementDetails` | speed, rotation and states for every stored position (off in `StatsOnly` and `Full` too) |
| `TrackWeapons` | weapons each player held |
| `TrackWeaponItems` | exact item and rarity of the weapons (`HitEvent.WeaponItem`, `WeaponShots.Items`) |
| `TrackBuilds` | built pieces and materials used |
| `TrackMaterials` | materials the replay owner picked up and had (the stock also needs `TrackBuilds`) |
| `TrackEdits` | edits, edit time and edit accuracy |
| `TrackGameplayCues` | gameplay cues (effects like healing or sliding) in the timeline |
| `CollectTimeline` | the full timeline of every update (biggest cost) |
| `PositionInterval` | seconds between two stored positions, default 1, 0 = every update |
| `IgnoredExportGroups` | further export group types of the library that should not be parsed |

Players, placements, knocks, eliminations, revives and reboots are always read.

### The timeline

With `CollectTimeline` (`ExportSettings.Full`) every update of the replay is stored as a typed object in `export.Timeline`.
Use the typed properties instead of `OfType`, IntelliSense shows all of them:

```csharp
using FortniteReplayReader.Models.NetFieldExports;
using MoreFortniteReplayDecompression.TimelineEvents;

ReplayExport export = ReplayExporter.Read("your-amazing-fortnite.replay", ExportSettings.Full);

// Updates of one export group class, already typed. Only the values sent in this update are set, the rest is null.
foreach (var (t, channel, health) in export.Of<HealthSet>())
{
    Console.WriteLine($"{t:F1}s channel {channel.Value}: {health.HealthCurrentValue} hp, {health.ShieldCurrentValue} shield");
}

// Pawn movement (position, rotation, velocity, view direction, ...)
foreach (MovementEvent movement in export.Movements.Take(10))
{
    Console.WriteLine($"{movement.T:F1}s {movement.PawnType}: {movement.ReplicatedMovement?.Location}");
}

// Actors that appeared, with their class
foreach (ChannelOpenedEvent opened in export.ChannelsOpened.Take(10))
{
    Console.WriteLine($"{opened.T:F1}s: {opened.Archetype}");
}
```

Also there: `export.Exports` (all group updates), `export.NetDeltas` (list element updates like stat counters, `DeltasOf<T>()`
for one class), `export.ChannelsClosed` and `export.Damage` (health and shield decreases).
The movement of the pawns is split off the `PlayerPawn` updates into the small `MovementEvent`; `Of<PlayerPawn>()` has the other
pawn fields (weapon, crouched, ...) with the movement fields empty.

### Many replays at once

`ReplayExporter.ReadMany` reads several replays at the same time. The results come back in the order of the paths, and a replay
that cannot be read is returned with its error instead of stopping the others.

```csharp
List<ReplayReadResult> results = ReplayExporter.ReadMany(
    Directory.EnumerateFiles("replays", "*.replay"),
    ExportSettings.StatsOnly,
    new ParallelReadOptions { MaxParallelReplays = 8 });

foreach (ReplayReadResult result in results)
{
    Console.WriteLine(result.Success
        ? $"{result.Path}: {result.Export!.Players.Count} players in {result.Duration.TotalSeconds:F1} s"
        : $"{result.Path}: {result.Error!.Message}");
}
```

By default all read replays stay in memory until `ReadMany` returns. For many or large replays, take what you
need from each replay as soon as it is read and let it go:

- `OnReplayRead` is your own function. `ReadMany` calls it once for every replay, right after that replay is read, also for
  replays that failed. It is called from several threads at once, so use `lock` when you add up values.
- `KeepResults = false` drops every replay after `OnReplayRead`, so only the replays that are currently being read are in memory.
  The returned list then only has the path, the error and the duration of each replay.

```csharp
double damage = 0;
object sync = new();

ReplayExporter.ReadMany(paths, ExportSettings.StatsOnly, new ParallelReadOptions
{
    KeepResults = false,
    OnReplayRead = result =>
    {
        PlayerStats? player = result.Export?.Player("Detect Bergii yh");
        lock (sync) damage += player?.DamageDealt ?? 0;
    },
});
```

| Option | Default | |
|---|---|---|
| `MaxParallelReplays` | number of cores | how many replays are read at the same time (lower it if the memory runs out) |
| `LargestFirst` | `true` | start with the largest files, so no large file runs alone at the end |
| `OnReplayRead` | none | your function, called for every replay as soon as it is read |
| `KeepResults` | `true` | `false`: drop every replay after `OnReplayRead` |
| `ContinueOnError` | `true` | `false`: the first error stops the reading and is thrown |
| `CancellationToken` | none | stop starting new replays (replays already being read are finished) |

## Performance tips

Measured on 16 cores with tournament replays (client replay about 20 MB, server replay about 80 MB).

### Turn on only what you need

| Server replay, 80 MB | Time |
|---|---|
| `ExportSettings.Full` (with timeline) | 2.0 s |
| `ExportSettings.StatsOnly` | 0.86 s |
| only `TrackHits` and `TrackHealth` | 0.56 s |

The timeline is by far the biggest cost in time and memory, only turn on `CollectTimeline` if you need it.
With `TrackPositions` and `TrackBuilds` both off, the movement of the pawns is not decoded at all, which saves about a quarter
of the read time.

### Many replays: server garbage collector

Switch on the server garbage collector in your program's .csproj. It makes parallel reading almost twice as fast
(40 replays: 4.5 s instead of 8.2 s) and needs a bit more memory:

```xml
<PropertyGroup>
  <ServerGarbageCollection>true</ServerGarbageCollection>
</PropertyGroup>
```

More parallel replays than cores do not help: 32 and 64 at the same time were as fast as 16.

### One replay per program start: no tiered compilation

The first read of a program also compiles the code, which takes about a second. If your program starts, reads one replay and
exits, compile everything optimized right away (first read about 1.0 s instead of 2.1 s):

```xml
<PropertyGroup>
  <TieredCompilation>false</TieredCompilation>
</PropertyGroup>
```

Don't combine it with many replays: there it makes reading slower (6.9 s instead of 4.5 s for 40 replays), because the normal
tiered compilation optimizes the code better over time. ReadyToRun did not help in our tests.

### Memory with many replays

With `KeepResults = false` the memory stays the same however many replays you read (about 1 GB at the peak for 32 server
replays at the same time). With `KeepResults = true` every result stays in memory until the end: about 6 MB per server replay with
the stats, a lot more with the timeline. For thousands of replays use `KeepResults = false` and `OnReplayRead`.

### Measure in Release

Debug builds are several times slower (300 server replays: 268 s in Debug, 41 s in Release). Start benchmarks with
"Start Without Debugging" (Ctrl+F5) in Visual Studio, an attached debugger slows the code down too.

### Query the timeline once

`export.Of<T>()`, `export.Movements` and the other timeline properties go through the whole timeline every time
(about 55 ms for a server replay with a million entries). Store the result if you use it more than once:

```csharp
var health = export.Of<HealthSet>().ToList(); // once

foreach (PlayerStats p in export.Players)
{
    var mine = health.Where(h => h.Channel == p.Channel).ToList();
}
```

### Filter with the metadata first

`ReplayExporter.ReadMetadata` takes a few milliseconds. Use it to skip replays you don't need before reading them fully.

## What the replay does not contain

Some things are simply not in the replay file, so this fork can't give them to you:

- **Inventory:** the items a player has are not recorded. The materials are calculated for the player who recorded the replay.
- **Farming:** how many materials the other players gathered is not recorded.
- **Players far away (client replays only):** a replay recorded by a player only has data about players that were close to them,
  so the stats of that player and their team are the most complete. Server replays contain every player.

## Thanks
Thanks to [Shiqan](https://github.com/Shiqan) for developing the original project that does the parsing and for keeping it updated -> [Shiqan/FortniteReplayDecompressor](https://github.com/Shiqan/FortniteReplayDecompressor)

## License
Licensed under the [MIT License](LICENSE).
