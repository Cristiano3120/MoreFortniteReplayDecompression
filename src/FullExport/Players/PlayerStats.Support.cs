namespace MoreFortniteReplayDecompression.Players;

/// <summary>Edits, revives, reboots, fall damage and time in the air.</summary>
public sealed partial class PlayerStats
{
    /// <summary>Gun type of the kill feed for fall damage (Fortnite's death cause <c>FallDamage</c>).</summary>
    public const byte FallDamageGunType = 1;

    /// <summary>Gun type of the kill feed for a knocked player who bled out (death cause <c>DBNOTimeout</c>).</summary>
    public const byte BleedOutGunType = 17;

    /// <summary>A health sample this many seconds before the fall damage shows the health before the fall.</summary>
    private const float FallHealthLookbackSeconds = 0.3f;

    /// <summary>Health that counts as "left" before a fall when the replay has no health of this player.</summary>
    private const float DefaultHealth = 100f;

    // --- Edits
    /// <summary>
    /// Every edit since the match start: the edit tool was taken out and put away again, confirmed or cancelled
    /// (needs <see cref="Export.ExportSettings.TrackEdits"/>). Only edits of pawns that were relevant for the recording are known.
    /// </summary>
    public List<EditEvent> Edits { get; } = [];

    /// <summary>Edits started since the match start, confirmed or cancelled (<see cref="Edits"/>).</summary>
    public int BuildsEdited => Edits.Count;

    /// <summary>Edits that were confirmed: the piece really changed.</summary>
    public int BuildsEditedSuccessfully => Edits.Count(e => e.Successful);

    /// <summary><see cref="BuildsEditedSuccessfully"/> / <see cref="BuildsEdited"/> (0..1), <c>null</c> without edits.</summary>
    public float? EditAccuracy => BuildsEdited > 0 ? (float)BuildsEditedSuccessfully / BuildsEdited : null;

    /// <summary>Seconds spent with the edit tool out since the match start, all edits together (confirmed and cancelled).</summary>
    public float EditTime => Edits.Sum(e => e.Duration ?? 0);

    /// <summary>
    /// Average seconds from taking the edit tool out to confirming the edit, over the confirmed edits with a known duration.
    /// <c>null</c> without such an edit.
    /// </summary>
    public float? AverageEditTime => Average(Edits.Where(e => e.Successful).Select(e => e.Duration));

    // --- Revives and reboots
    /// <summary>
    /// Knocked teammates this player revived since the match start. The replay only says that a knocked player got up, not who
    /// helped: the reviver is the teammate closest to the knocked player at that moment (at most 5 m away, needs positions).
    /// </summary>
    public List<ReviveEvent> RevivesGiven { get; } = [];

    /// <summary>Times this player was knocked and got up again since the match start (revived by a teammate).</summary>
    public List<ReviveEvent> RevivesReceived { get; } = [];

    /// <summary>Knocked teammates this player revived (<see cref="RevivesGiven"/>).</summary>
    public int RevivedOthers => RevivesGiven.Count;

    /// <summary>How often this player was revived (<see cref="RevivesReceived"/>).</summary>
    public int GotRevived => RevivesReceived.Count;

    /// <summary>Epic's revives from the end-of-match stats, only for the replay owner (to compare with <see cref="RevivedOthers"/>).</summary>
    public uint? EpicRevives => EpicMatchStats?.Revives;

    /// <summary>Eliminated teammates this player brought back at a reboot van since the match start.</summary>
    public List<RebootEvent> RebootsGiven { get; } = [];

    /// <summary>Times this player was brought back at a reboot van since the match start.</summary>
    public List<RebootEvent> RebootsReceived { get; } = [];

    /// <summary>Teammates this player rebooted (<see cref="RebootsGiven"/>).</summary>
    public int RebootedOthers => RebootsGiven.Count;

    /// <summary>How often this player was rebooted (<see cref="RebootsReceived"/>).</summary>
    public int GotRebooted => RebootsReceived.Count;

    // --- Fall damage
    /// <summary>
    /// Damage taken from falling and from landing with the glider since the match start (needs <see cref="Export.ExportSettings.TrackHits"/>).
    /// Fall damage that would be more than the health left only counts with the health left (as far as the replay has this player's health).
    /// Not part of <see cref="DamageTaken"/> (only hits), but part of <see cref="HealthLost"/>.
    /// </summary>
    public float FallDamageTaken { get; private set; }

    /// <summary>The single falls that are summed up in <see cref="FallDamageTaken"/>.</summary>
    public List<FallDamageEvent> FallDamageEvents { get; } = [];

    /// <summary>
    /// <c>true</c> if the final elimination of this player was caused by fall damage: the player fell to death, or was knocked by
    /// falling and bled out. From the death cause of the kill feed (<see cref="EliminationEvent.GunType"/> <see cref="FallDamageGunType"/>).
    /// </summary>
    public bool DiedToFallDamage { get; private set; }

    /// <summary>
    /// Eliminations of this player by fall damage since the match start: more than one if the player was rebooted and fell to death again.
    /// Counted like <see cref="DiedToFallDamage"/>, but for every elimination (<see cref="Deaths"/>), not only the final one.
    /// </summary>
    public int FallDeaths { get; private set; }

    // --- Storm surge
    /// <summary>
    /// Surge ticks that damaged this player since the match start (needs <see cref="Export.ExportSettings.TrackHits"/>). In tournaments the
    /// teams with the least damage dealt lose health every few seconds in the late game. A tick that hit no health and no shield is not counted.
    /// </summary>
    public List<SurgeHitEvent> SurgeDamageEvents { get; } = [];

    /// <summary>How often the surge damaged this player (<see cref="SurgeDamageEvents"/>).</summary>
    public int SurgeHits => SurgeDamageEvents.Count;

    /// <summary>
    /// Health and shield lost to the surge since the match start. Not part of <see cref="DamageTaken"/> (only hits) and not of
    /// <see cref="StormDamageTaken"/>, but part of <see cref="HealthLost"/>.
    /// </summary>
    public float SurgeDamageTaken { get; private set; }

    // --- Time in the air
    /// <summary>
    /// Seconds in the air since the match start until the final elimination: skydiving, gliding, jumping and falling
    /// (needs <see cref="Export.ExportSettings.TrackPositions"/>). Includes the drop from the Battle Bus.
    /// </summary>
    public float TimeInAir { get; private set; }

    private void FinishEdits(float start)
    {
        Edits.Clear();
        Edits.AddRange(RawEdits.Where(e => e.T >= start));
    }

    private void FinishSupport(float start)
    {
        RevivesGiven.Clear();
        RevivesReceived.Clear();
        RebootsGiven.Clear();
        RebootsReceived.Clear();

        RevivesGiven.AddRange(RawRevivesGiven.Where(r => r.T >= start));
        RevivesReceived.AddRange(RawRevivesReceived.Where(r => r.T >= start));
        RebootsGiven.AddRange(RawRebootsGiven.Where(r => r.T >= start));
        RebootsReceived.AddRange(RawRebootsReceived.Where(r => r.T >= start));
    }

    private void FinishFalls(float start)
    {
        FallDamageEvents.Clear();
        FallDamageTaken = 0;

        foreach ((float t, float amount) in RawFallDamage)
        {
            if (t < start)
            {
                continue;
            }

            float left = DefaultHealth;
            int before = HealthTimeline.FindLastIndex(h => h.T <= t - FallHealthLookbackSeconds);
            if (before >= 0)
            {
                left = Math.Max(0, HealthTimeline[before].Health);
            }

            float taken = Math.Min(amount, left);
            FallDamageEvents.Add(new FallDamageEvent(t, taken));
            FallDamageTaken += taken;
        }

        FallDeaths = DeathEvents.Count(e => !e.IsKnock && IsFallDeath(e));
        DiedToFallDamage = DeathTime is { } death && DeathEvents.LastOrDefault(e => !e.IsKnock && e.T == death) is { } final && IsFallDeath(final);
    }

    /// <summary>The elimination was a fall, or the player was knocked by a fall and bled out.</summary>
    private bool IsFallDeath(EliminationEvent elimination)
    {
        if (elimination.GunType == FallDamageGunType)
        {
            return true;
        }

        EliminationEvent? knock = DeathEvents.LastOrDefault(e => e.IsKnock && e.T <= elimination.T && elimination.T - e.T <= MaxKnockAgeSeconds);
        return elimination.GunType == BleedOutGunType && knock?.GunType == FallDamageGunType;
    }

    private void FinishSurge(float start)
    {
        SurgeDamageEvents.Clear();
        SurgeDamageEvents.AddRange(RawSurgeHits.Where(s => s.T >= start));
        SurgeDamageTaken = SurgeDamageEvents.Sum(s => s.Amount);
    }

    private void FinishAir(float start, float matchEnd)
    {
        TimeInAir = 0;
        float end = DeathTime ?? matchEnd;
        float? since = null;

        foreach ((float t, bool inAir) in RawAirChanges)
        {
            if (inAir)
            {
                since ??= t;
            }
            else if (since is { } from)
            {
                TimeInAir += Overlap(from, t);
                since = null;
            }
        }

        if (since is { } open)
        {
            TimeInAir += Overlap(open, end);
        }

        float Overlap(float from, float to) => Math.Max(0, Math.Min(to, end) - Math.Max(from, start));
    }
}
