using FortniteReplayReader.Models;
using FortniteReplayReader.Models.Events;
using MoreFortniteReplayDecompression.Match;
using MoreFortniteReplayDecompression.StronglyTypedIds;
using Unreal.Core.Models;

namespace MoreFortniteReplayDecompression.Players;

/// <summary>
/// All values of one player. The key is the PlayerState channel.
/// Damage and hits only count from <see cref="MatchStartTime"/> (start of the Battle Bus);
/// damage on the starter island is kept separately in the <c>PreMatch*</c> properties.
/// Damage from hits (<see cref="DamageDealt"/>, <see cref="DamageTaken"/>) and damage derived from health changes
/// (<see cref="HealthLost"/>) are separate sources and can differ.
/// </summary>
public sealed partial class PlayerStats
{
    /// <summary>Health below or equal to this is "dead or knocked" (a knocked player shows 1 hp), increases from there are no healing.</summary>
    private const float DeadHealth = 1f;

    /// <summary>A health or shield loss within this many seconds of a hit belongs to the hit and is not storm damage.</summary>
    private const float HitWindowSeconds = 0.25f;

    /// <summary>Position samples further apart than this are a gap (pawn not relevant), not time spent at one place.</summary>
    private const float MaxSampleGapSeconds = 5f;

    public ChannelIndex Channel { get; internal set; }

    /// <summary>Replay time (seconds) from which damage counts: start of the Battle Bus. <c>null</c> = not detected, then everything counts.</summary>
    public float? MatchStartTime { get; internal set; }

    // Raw data over the whole replay; the public sums are computed in Finish() from MatchStartTime on.
    internal List<HitEvent> RawDealt { get; } = [];
    internal List<HitEvent> RawTaken { get; } = [];
    internal List<(float T, float Amount)> RawStructure { get; } = [];
    internal List<(float T, float Amount)> RawHealthLoss { get; } = [];
    internal List<(float T, bool Downed)> RawDownedChanges { get; } = [];
    internal List<WeaponChange> RawWeaponChanges { get; } = [];
    internal List<(float T, string Weapon, string? Item)> RawShots { get; } = [];
    internal List<BuildEvent> RawBuilds { get; } = [];
    internal List<MaterialPickup> RawMaterialPickups { get; } = [];
    internal List<MaterialPickup> RawMaterialDrops { get; } = [];
    internal List<EliminationEvent> RawEliminations { get; } = [];
    internal List<EliminationEvent> RawDeaths { get; } = [];
    internal double RawDistance { get; set; }
    internal List<EditEvent> RawEdits { get; } = [];
    internal List<ReviveEvent> RawRevivesGiven { get; } = [];
    internal List<ReviveEvent> RawRevivesReceived { get; } = [];
    internal List<RebootEvent> RawRebootsGiven { get; } = [];
    internal List<RebootEvent> RawRebootsReceived { get; } = [];
    internal List<float> RawRebootTimes { get; } = [];
    internal List<(float Start, float? End)> RawRebootVanUse { get; } = [];
    internal uint LastRebootCounter { get; set; }
    internal List<(float T, float Amount)> RawFallDamage { get; } = [];
    internal List<SurgeHitEvent> RawSurgeHits { get; } = [];
    internal List<(float T, bool InAir)> RawAirChanges { get; } = [];

    // --- Identity (from FortPlayerState; the name comes from the library's standard result)
    public int? Id { get; internal set; }
    public string? EpicId { get; internal set; }
    public string? BotId { get; internal set; }
    public bool IsBot { get; internal set; }
    public int? TeamIndex { get; internal set; }
    public int? Placement { get; internal set; }

    /// <summary>
    /// Kill score of the FortPlayerState (server value at the end of the recording). Like <see cref="Eliminations"/> it keeps counting
    /// after this player was eliminated, so it can be higher than Epic's value (see <see cref="EliminationsBeforeDeath"/>).
    /// </summary>
    public uint? Kills { get; internal set; }
    public uint? TeamKills { get; internal set; }

    /// <summary>The player who recorded the replay. Only this player has <see cref="EpicMatchStats"/>.</summary>
    public bool IsReplayOwner { get; internal set; }

    /// <summary>
    /// Epic's own end-of-match statistics of the replay owner (AthenaMatchStats event of the replay), <c>null</c> for everyone else.
    /// This is what Epic shows after the match and what tournament trackers use for eliminations.
    /// </summary>
    public Stats? EpicMatchStats { get; internal set; }

    /// <summary>Entry of the library's standard result (name, cosmetics, locations, ...), linked after reading.</summary>
    public PlayerData? Data { get; internal set; }

    public string? Name => Data?.PlayerName ?? Data?.PlayerNameCustomOverride ?? EpicId ?? BotId;

    // --- Eliminations (kill feed, from the match start, without self and team eliminations)
    /// <summary>Enemies this player knocked down.</summary>
    public int Knocks { get; private set; }

    /// <summary>
    /// All eliminations credited to this player over the whole match, from the match start to the end of the recording.
    /// <para>
    /// Credit follows Fortnite's rule: the player who knocked the victim gets the elimination, also if someone else finished it.
    /// A rebooted enemy that is eliminated again counts twice (see <see cref="UniqueEliminations"/>).
    /// </para>
    /// <para>
    /// This also counts eliminations that are credited <b>after this player was eliminated</b>: a teammate finishes one of this player's knocks,
    /// or the last shots / an explosive still eliminate an enemy. Epic does not count those, see <see cref="EliminationsBeforeDeath"/>.
    /// </para>
    /// </summary>
    public int Eliminations { get; private set; }

    /// <summary>
    /// Eliminations credited to this player up to and including the moment this player was finally eliminated
    /// (all of them if the player survived). Same credit rule as <see cref="Eliminations"/>.
    /// <para>
    /// This is how Epic counts: the end-of-match stats (<see cref="EpicMatchStats"/>) are written when the player is eliminated,
    /// so eliminations credited afterwards are missing there. Matched Epic's eliminations in all 11 skin cup matches,
    /// while <see cref="Eliminations"/> was 2 higher in one match (two eliminations 0.5 s and 3.4 s after the player's death).
    /// </para>
    /// Use this to compare with Epic or tournament trackers, and <see cref="Eliminations"/> for everything the player caused.
    /// </summary>
    public int EliminationsBeforeDeath { get; private set; }

    /// <summary>Different enemies credited to this player (a rebooted player counts once).</summary>
    public int UniqueEliminations { get; private set; }

    public List<EliminationEvent> EliminationEvents { get; } = [];

    /// <summary>
    /// Eliminations of enemies this player damaged in the <see cref="AssistWindowSeconds"/> seconds before they were knocked
    /// (or eliminated without a knock), credited to someone else.
    /// </summary>
    public int Assists => AssistEvents.Count;

    /// <summary>The eliminations counted in <see cref="Assists"/>.</summary>
    public List<EliminationEvent> AssistEvents { get; } = [];

    /// <summary>Damage at most this many seconds before the knock / elimination counts for an assist.</summary>
    public const float AssistWindowSeconds = 15f;

    /// <summary>Damage cues arrive slightly after the knock; hits this many seconds after it still count for an assist.</summary>
    private const float AssistLateHitSeconds = 0.3f;

    /// <summary>A knock older than this (seconds) before the elimination is not the knock of that elimination.</summary>
    private const float MaxKnockAgeSeconds = 90f;

    /// <summary>How often this player was eliminated (more than once after a reboot).</summary>
    public int Deaths { get; private set; }

    public List<EliminationEvent> DeathEvents { get; } = [];

    /// <summary>Replay time of the final elimination of this player, <c>null</c> if the player survived until the end.</summary>
    public float? DeathTime { get; private set; }

    public bool IsEliminated => DeathTime is not null;

    /// <summary>Seconds from the match start until the final elimination (or the end of the match).</summary>
    public float TimeAlive { get; private set; }

    // --- Health / shield
    /// <summary>Complete health history including the time before the match start.</summary>
    public List<HealthSample> HealthTimeline { get; } = [];

    public float MaxHealth { get; private set; }
    public float MaxShield { get; private set; }

    /// <summary>Health at the end: 0 if the player was eliminated, otherwise the last known value. <c>null</c> if the replay has no health of this player.</summary>
    public float? FinalHealth { get; private set; }

    /// <summary>Shield at the end: 0 if the player was eliminated, otherwise the last known value.</summary>
    public float? FinalShield { get; private set; }

    /// <summary>Lowest health since the match start.</summary>
    public float? MinHealth { get; internal set; }

    /// <summary>Sum of health+shield decreases since the match start (storm, fall and self damage included).</summary>
    public float HealthLost { get; internal set; }

    public int HealthLossEvents { get; internal set; }

    /// <summary>Health+shield lost before the match start (starter island); not included in <see cref="HealthLost"/>.</summary>
    public float PreMatchHealthLost { get; internal set; }

    /// <summary>Health gained since the match start, without the jumps of a revive, a reboot or a respawn.</summary>
    public float HealthHealed { get; private set; }

    /// <summary>Shield gained since the match start.</summary>
    public float ShieldHealed { get; private set; }

    /// <summary>Times this player was knocked down.</summary>
    public List<DownedInterval> DownedIntervals { get; } = [];

    // --- Damage dealt (BatchedDamageCues, attacker = this player)
    /// <summary>
    /// Damage dealt to players since the match start, as the replay reports it (this is also what Epic's end-of-match stats count).
    /// <list type="bullet">
    /// <item>Includes damage to knocked players (<see cref="DamageDealtToDowned"/>).</item>
    /// <item>
    /// Includes overkill damage: a hit that knocks or eliminates counts with the full damage of the weapon, even if the victim had
    /// less health left (see <see cref="OverkillDamage"/> and <see cref="DamageDealtWithoutOverkill"/>).
    /// </item>
    /// </list>
    /// </summary>
    public float DamageDealt { get; internal set; }

    /// <summary>
    /// Part of <see cref="DamageDealt"/> that was dealt with projectile weapons: weapons that shoot a real projectile which flies
    /// to the target, such as the slingshot or a launcher (see <see cref="HitEvent.IsProjectileHit"/>).
    /// This damage is already included in <see cref="DamageDealt"/>; the property only shows it separately.
    /// Some trackers do not count this damage, see <see cref="DamageDealtWithoutProjectiles"/>.
    /// </summary>
    public float ProjectileDamageDealt { get; internal set; }

    /// <summary><see cref="DamageDealt"/> without <see cref="ProjectileDamageDealt"/>: only the damage of weapons that hit instantly.</summary>
    public float DamageDealtWithoutProjectiles => DamageDealt - ProjectileDamageDealt;

    /// <summary>Hits with projectile weapons (see <see cref="ProjectileDamageDealt"/>). All of them are also in <see cref="Hits"/>.</summary>
    public int ProjectileHits { get; internal set; }

    /// <summary>
    /// Part of <see cref="DamageDealt"/> that went beyond the health and shield the victims had left (sum of <see cref="HitEvent.Overkill"/>).
    /// <para>
    /// Only available in server replays. The overkill of a hit needs the health of the victim, and a normal (client) replay only
    /// contains the health of the player who recorded it. The value is <c>null</c> as soon as one hit of this player has an unknown
    /// overkill, which in a client replay is every player who hit an enemy. Also <c>null</c> if
    /// <see cref="Export.ExportSettings.TrackHealth"/> is off.
    /// </para>
    /// <para>The value is calculated from the health timeline of the victims and can be off by a few points per fatal hit.</para>
    /// </summary>
    public float? OverkillDamage { get; internal set; }

    /// <summary>
    /// <see cref="DamageDealt"/> without <see cref="OverkillDamage"/>: the health and shield this player really took away.
    /// <c>null</c> if the overkill is unknown (only available in server replays, see <see cref="OverkillDamage"/>).
    /// </summary>
    public float? DamageDealtWithoutOverkill => OverkillDamage is { } overkill ? DamageDealt - overkill : null;
    public float DamageDealtWithoutKnocked => DamageDealt - DamageDealtToDowned;
    public int Hits { get; internal set; }
    public int CriticalHits { get; internal set; }
    public int ShieldHits { get; internal set; }
    public int FatalHits { get; internal set; }

    /// <summary>
    /// A knocked player is protected for about 2 seconds after the knock: hits in this time have 0 damage.
    /// Hits within this time after the knock always count as protected.
    /// Measured on the skin cup replays: all 70 hits in the first second had 0 damage.
    /// </summary>
    public const float KnockProtectionSureSeconds = 1f;

    /// <summary>
    /// Hits between <see cref="KnockProtectionSureSeconds"/> and this time after the knock only count as protected if they have 0 damage,
    /// because the end of the protection is not exact in the replay (0 damage hits until 1.96 s, sometimes up to 2.8 s; hits with damage from 1.72 s).
    /// Later hits never count as protected, even with 0 damage.
    /// </summary>
    public const float KnockProtectionMaxSeconds = 3f;

    /// <summary>
    /// Hits on players that were already knocked: <see cref="DownedHitsDuringProtection"/> + <see cref="DownedHitsAfterProtection"/>.
    /// All of them are also in <see cref="Hits"/>.
    /// </summary>
    public int DownedHits { get; internal set; }

    /// <summary>
    /// Hits on knocked players during the knock protection (see <see cref="HitEvent.IsDuringKnockProtection"/>).
    /// The player is protected in this time, so these hits count as hits but have 0 damage.
    /// </summary>
    public int DownedHitsDuringProtection { get; internal set; }

    /// <summary>Hits on knocked players after the protection ended. These hits have normal damage.</summary>
    public int DownedHitsAfterProtection { get; internal set; }

    /// <summary>Damage to structures and other non-player objects (sum only).</summary>
    public float DamageDealtToStructures { get; internal set; }
    public int StructureHits { get; internal set; }
    public List<HitEvent> DamageDealtEvents { get; } = [];

    /// <summary>Damage dealt to players before the match start (starter island); not included in <see cref="DamageDealt"/>.</summary>
    public float PreMatchDamageDealt { get; internal set; }

    public int PreMatchHits { get; internal set; }

    /// <summary>The single hits dealt before the match start (starter island), so they can be checked.</summary>
    public List<HitEvent> PreMatchDamageDealtEvents { get; } = [];

    // Breakdown of DamageDealt (these amounts are already included in DamageDealt)
    /// <summary>Damage to knocked players: <see cref="DamageDealtToDownedDuringProtection"/> + <see cref="DamageDealtToDownedAfterProtection"/>.</summary>
    public float DamageDealtToDowned { get; internal set; }

    /// <summary>Damage to knocked players during the knock protection (see <see cref="DownedHitsDuringProtection"/>). Should always be 0.</summary>
    public float DamageDealtToDownedDuringProtection { get; internal set; }

    /// <summary>Damage to knocked players after the protection ended.</summary>
    public float DamageDealtToDownedAfterProtection { get; internal set; }

    public float DamageDealtToTeammates { get; internal set; }
    public float DamageDealtToSelf { get; internal set; }

    // --- Damage taken (BatchedDamageCues, victim = this player)
    public float DamageTaken { get; internal set; }

    /// <summary>
    /// Part of <see cref="DamageTaken"/> that came from projectile weapons such as the slingshot (see <see cref="HitEvent.IsProjectileHit"/>).
    /// Already included in <see cref="DamageTaken"/>.
    /// </summary>
    public float ProjectileDamageTaken { get; internal set; }
    public int HitsTaken { get; internal set; }
    public List<HitEvent> DamageTakenEvents { get; } = [];

    /// <summary>Damage taken before the match start; not included in <see cref="DamageTaken"/>.</summary>
    public float PreMatchDamageTaken { get; internal set; }

    /// <summary>The single hits taken before the match start.</summary>
    public List<HitEvent> PreMatchDamageTakenEvents { get; } = [];

    // --- Movement, storm, supply drops, weapons
    /// <summary>
    /// Pawn positions over the whole replay (at most one per <see cref="Export.ExportSettings.PositionInterval"/>, 0 = every update).
    /// Only while the pawn was relevant for the recording client.
    /// </summary>
    public List<PositionSample> Positions { get; } = [];

    /// <summary>
    /// Velocity, rotation and states (crouched, sprinting, skydiving, ...) of the pawn, one sample for every entry in
    /// <see cref="Positions"/>. Empty unless <see cref="Export.ExportSettings.TrackMovementDetails"/> is on.
    /// </summary>
    public List<MovementSample> Movement { get; } = [];

    /// <summary>Horizontal distance the pawn moved on the ground since the match start, in meters (skydiving, gliding and teleports excluded).</summary>
    public float DistanceTraveled { get; private set; }

    /// <summary>Seconds outside the safe zone since the match start (only while positions are known).</summary>
    public float TimeInStorm { get; private set; }

    /// <summary>Health+shield lost while in the storm without a hit at the same time. Needs health data (replay owner and team).</summary>
    public float StormDamageTaken { get; private set; }

    /// <summary>Distance to every supply drop of the match when it appeared (only while this player was alive and its position known).</summary>
    public List<SupplyDropDistance> SupplyDropDistances { get; } = [];

    /// <summary>Every weapon / item the player switched to, in replay order.</summary>
    public List<WeaponChange> EquippedWeapons { get; } = [];

    // --- Fights and time to kill
    /// <summary>
    /// Every fight of this player against one opponent since the match start, in time order (see <see cref="FightEvent"/> for how a
    /// fight is found and <see cref="FightRules"/> for when it ends). A fight against a team is one fight per opponent player.
    /// </summary>
    public List<FightEvent> Fights { get; } = [];

    /// <summary>Fights in which this player knocked or eliminated the opponent.</summary>
    public int FightsWon => Fights.Count(f => f.Outcome == FightOutcome.Won);

    /// <summary>Fights in which the opponent knocked or eliminated this player.</summary>
    public int FightsLost => Fights.Count(f => f.Outcome == FightOutcome.Lost);

    /// <summary>
    /// Average seconds from this player's first hit to knocking the opponent, over all fights with a knock by this player
    /// (<see cref="FightEvent.TimeToKnock"/>). <c>null</c> without such a fight.
    /// </summary>
    public float? AverageTimeToKnock => Average(Fights.Select(f => f.TimeToKnock));

    /// <summary>Fastest <see cref="FightEvent.TimeToKnock"/> of this player, <c>null</c> without a knock in a fight.</summary>
    public float? FastestTimeToKnock => Fights.Min(f => f.TimeToKnock);

    /// <summary>
    /// Average seconds from this player's first hit to the opponent's elimination credited to this player, including finishing the
    /// knocked opponent (<see cref="FightEvent.TimeToKill"/>). <c>null</c> without such a fight.
    /// </summary>
    public float? AverageTimeToKill => Average(Fights.Select(f => f.TimeToKill));

    /// <summary>Fastest <see cref="FightEvent.TimeToKill"/> of this player, <c>null</c> without an elimination in a fight.</summary>
    public float? FastestTimeToKill => Fights.Min(f => f.TimeToKill);

    private static float? Average(IEnumerable<float?> values)
    {
        List<float> known = [.. values.Where(v => v is not null).Select(v => v!.Value)];
        return known.Count > 0 ? known.Average() : null;
    }

    // --- Shots fired and accuracy
    /// <summary>
    /// Shots fired since the match start: one per bullet, shell or projectile, so one per ammo used. A burst counts every bullet,
    /// a shotgun shot counts once (not per pellet), a slingshot or launcher shot once. Melee hits (pickaxe) and items that are no
    /// weapons (sprays, brooms, grapple gloves, ...) are not shots.
    /// <para>
    /// The replay has no shot event: a shot is read from the weapon (its ammo goes down, its fire time changes), so only shots of
    /// weapons that were relevant for the recording are known. Like all stats this is complete for the replay owner and the players
    /// near them in a client replay, and for everyone in a server replay. A shot right before a reload can be missed when the ammo
    /// went down and up again between two updates of the weapon.
    /// </para>
    /// </summary>
    public int ShotsFired { get; internal set; }

    /// <summary>Shots fired and hits per weapon class, most shots first (see <see cref="ShotsFired"/>).</summary>
    public List<WeaponShots> WeaponShots { get; } = [];

    /// <summary>
    /// Hits on other players with the weapons in <see cref="WeaponShots"/> since the match start: the hits that go with
    /// <see cref="ShotsFired"/>. Unlike <see cref="Hits"/> it leaves out hits with weapons that fire no shots (pickaxe) and hits
    /// on the player themself. Hits on knocked players and teammates count.
    /// </summary>
    public int AccuracyHits { get; internal set; }

    /// <summary>
    /// <see cref="AccuracyHits"/> / <see cref="ShotsFired"/>: the share of shots that hit a player, <c>null</c> without shots.
    /// <para>
    /// Not the same as Epic's accuracy (<see cref="EpicAccuracy"/>). Epic counts every shotgun pellet as a shot and every pellet that
    /// hits as a hit (checked on the skin cup replays: one break action shotgun shot = 10 shots for Epic, a pump shot = 12). The
    /// replay only has one hit per shot and victim, not the pellets, so Epic's value cannot be computed from it.
    /// </para>
    /// </summary>
    public float? Accuracy => ShotsFired > 0 ? (float)AccuracyHits / ShotsFired : null;

    /// <summary>Epic's own accuracy from the end-of-match stats (0..1), only for the replay owner. Counts shotgun pellets, see <see cref="Accuracy"/>.</summary>
    public float? EpicAccuracy => EpicMatchStats?.Accuracy;

    public List<PlayerStats> Teammates { get; } = [];

    // --- Building and materials
    /// <summary>Materials one built piece costs (every piece type and material).</summary>
    public const int MaterialsPerBuild = 10;

    /// <summary>
    /// Pieces this player built since the match start (edits are not builds). The pieces of the player who recorded the replay are
    /// known (their client predicts them). For everyone else the replay only says which team built a piece, so it is given to the
    /// nearest teammate. Pieces built while out of the recording client's relevance are missing.
    /// </summary>
    public List<BuildEvent> Builds { get; } = [];

    /// <summary>Materials spent on <see cref="Builds"/>, per material.</summary>
    public Materials MaterialsUsed { get; private set; }

    /// <summary>
    /// Materials gathered (Epic's end-of-match value), only for the replay owner, otherwise <c>null</c>.
    /// See <see cref="MaterialsPickedUp"/> for the split per material.
    /// </summary>
    public uint? MaterialsGathered => EpicMatchStats?.MaterialsGathered;

    /// <summary>Materials used according to Epic's end-of-match stats, only for the replay owner (to compare with <see cref="MaterialsUsed"/>).</summary>
    public uint? EpicMaterialsUsed => EpicMatchStats?.MaterialsUsed;

    /// <summary>The most a player can carry of each material.</summary>
    public const int MaxMaterials = 500;

    /// <summary>
    /// Material stacks this player picked up since the match start, farming included. Only for the replay owner, empty for everyone else.
    /// </summary>
    public List<MaterialPickup> MaterialPickups { get; } = [];

    /// <summary>Material stacks this player dropped since the match start (also at a death). Only for the replay owner.</summary>
    public List<MaterialPickup> MaterialDrops { get; } = [];

    /// <summary>
    /// Sum of <see cref="MaterialPickups"/> per material. Can be higher than <see cref="MaterialsGathered"/>: pickups with a full
    /// stock (<see cref="MaxMaterials"/>) count completely, and so do own stacks that were picked up again.
    /// </summary>
    public Materials MaterialsPickedUp { get; private set; }

    /// <summary>
    /// Materials the player had over time. <b>Calculated</b>, not recorded: pickups - builds - drops, at most <see cref="MaxMaterials"/>
    /// per material and 0 after a death, so it can be off. Only for the replay owner, and only useful with <c>TrackBuilds</c>.
    /// </summary>
    public List<MaterialSample> MaterialStock { get; } = [];

    /// <summary>Calculated materials at replay time <paramref name="t"/>, see <see cref="MaterialStock"/>. <c>null</c> if unknown.</summary>
    public Materials? MaterialsAt(float t)
    {
        int index = MaterialStock.FindLastIndex(s => s.T <= t);
        return index < 0 ? null : MaterialStock[index].Stock;
    }

    /// <summary>Position at replay time <paramref name="t"/> (nearest sample), <c>null</c> if no sample is close enough.</summary>
    public FVector? PositionAt(float t)
    {
        if (Positions.Count == 0)
        {
            return null;
        }

        int index = Positions.BinarySearch(new PositionSample(t, null!), Comparer<PositionSample>.Create((a, b) => a.T.CompareTo(b.T)));
        if (index < 0)
        {
            index = ~index;
        }

        PositionSample? best = null;
        foreach (int i in new[] { index - 1, index })
        {
            if (i >= 0 && i < Positions.Count && (best is null || Math.Abs(Positions[i].T - t) < Math.Abs(best.Value.T - t)))
            {
                best = Positions[i];
            }
        }

        return best is { } sample && Math.Abs(sample.T - t) <= MaxSampleGapSeconds
            ? sample.Location
            : null;
    }

    /// <summary>Materials this player spent on building from the match start until replay time <paramref name="t"/>.</summary>
    public Materials MaterialsUsedUntil(float t)
    {
        Materials used = new();
        foreach (BuildEvent build in Builds)
        {
            if (build.T > t)
            {
                break;
            }

            used = used.Add(build.Material, MaterialsPerBuild);
        }

        return used;
    }

    /// <summary><c>true</c> if the player was knocked down at replay time <paramref name="t"/>.</summary>
    public bool IsDowned(float t)
    {
        return DownedIntervals.Any(d => d.Contains(t));
    }

    /// <summary>
    /// Sets the properties <see cref="MaxHealth"/> and <see cref="MaxShield"/>
    /// </summary>
    internal void SetMaxHealthAndShield(float maxHealth, float maxShield)
    {
        MaxHealth = maxHealth;
        MaxShield = maxShield;
    }
}
