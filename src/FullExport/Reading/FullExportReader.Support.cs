using System.Diagnostics.CodeAnalysis;
using FortniteReplayReader.Models.NetFieldExports;
using MoreFortniteReplayDecompression.Players;
using MoreFortniteReplayDecompression.StronglyTypedIds;
using Unreal.Core;
using Unreal.Core.Models;

namespace MoreFortniteReplayDecompression.Reading;

/// <summary>Edits, revives, reboots, fall damage and time in the air.</summary>
public sealed partial class FullExportReader
{
    /// <summary>Parameterless RPC on the pawn when an edit is confirmed and the piece changes.</summary>
    private const string SuccessfulEditRpc = "NetMulticast_SuccessfulBuildingEdit";

    /// <summary>
    /// The confirmation of an edit is read in the same frame as putting the edit tool away, usually right after it.
    /// A confirmation at most this many seconds after the tool was put away belongs to that edit.
    /// </summary>
    private const float EditConfirmSeconds = 0.05f;

    /// <summary>Only teammates at most this far away (cm) from a knocked player who gets up can have revived them.</summary>
    private const double MaxReviveDistance = 500;

    /// <summary>
    /// The reboot is done (the player's reboot counter goes up) up to ~3 s after the teammate stopped using the reboot van.
    /// A van use that ended at most this many seconds before is the one of the reboot.
    /// </summary>
    private const float RebootDoneSeconds = 6f;

    /// <summary>Gameplay effects of fall damage: a normal fall and the landing damage of the glider (ground rush).</summary>
    private static readonly string[] FallDamageEffects = ["FallingDamage", "GroundRushLanding"];

    /// <summary>Packed movement mode of a falling pawn (<c>MOVE_Falling</c>, the top bit is the ground mode).</summary>
    private const byte FallingMovementMode = 3;

    /// <summary>Packed custom movement mode of a gliding pawn (custom modes start at 16).</summary>
    private const byte GlidingMovementMode = 19;

    // Channel of the bunch that is being read, for RPCs without parameters (they only show up as a field header).
    private uint _bunchChannel;

    private readonly Dictionary<ChannelGuid, List<(float T, bool Editing)>> _pawnEditTool = new();
    private readonly Dictionary<ChannelGuid, List<float>> _pawnEditConfirms = new();
    private readonly Dictionary<ChannelGuid, bool> _pawnEditing = new();

    private readonly List<(float T, ChannelGuid Pawn, List<(ChannelGuid Pawn, double Distance)> Nearby)> _pendingRevives = [];
    private readonly List<(float T, ChannelGuid Pawn, float Amount)> _pendingFalls = [];
    private readonly Dictionary<uint, EnvironmentDamage> _environmentEffectCache = new();

    private readonly Dictionary<ChannelGuid, byte> _pawnMovementMode = new();
    private readonly Dictionary<ChannelGuid, List<(float T, bool InAir)>> _pawnAirChanges = new();

    public override bool ReceivedReplicatorBunch(DataBunch bunch, FBitArchive archive, uint? repObject, bool bHasRepLayout)
    {
        _bunchChannel = bunch.ChIndex;
        return base.ReceivedReplicatorBunch(bunch, archive, repObject, bHasRepLayout);
    }

    public override bool ReadFieldHeaderAndPayload(FBitArchive archive, NetFieldExportGroup group, out NetFieldExport? outField, [NotNullWhen(true)] out uint? payload)
    {
        bool read = base.ReadFieldHeaderAndPayload(archive, group, out outField, out payload);

        if (read && _settings.TrackEdits && outField?.Name == SuccessfulEditRpc &&
            _channelGuid.TryGetValue(new ChannelIndex(_bunchChannel), out ChannelGuid pawn))
        {
            AddToList(_pawnEditConfirms, pawn, CurrentTimeSeconds);
        }

        return read;
    }

    /// <summary>Stores when the pawn took the edit tool out or put it away.</summary>
    private void TrackEditTool(ChannelGuid pawnGuid, uint weaponGuid)
    {
        bool editing = ToolOfWeapon(weaponGuid) == HeldTool.Edit;
        if (_pawnEditing.GetValueOrDefault(pawnGuid) == editing)
        {
            return;
        }

        _pawnEditing[pawnGuid] = editing;
        AddToList(_pawnEditTool, pawnGuid, (CurrentTimeSeconds, editing));
    }

    /// <summary>A knocked pawn got up: remembers the pawns close to it (one of the teammates revived it).</summary>
    private void TrackGotUp(ChannelGuid pawnGuid)
    {
        List<(ChannelGuid Pawn, double Distance)> nearby = [];
        if (_pawnCurrentLocation.TryGetValue(pawnGuid, out FVector? location))
        {
            foreach ((ChannelGuid other, FVector otherLocation) in _pawnCurrentLocation)
            {
                if (other == pawnGuid || !_liveGuidChannel.ContainsKey(other))
                {
                    continue;
                }

                double dx = otherLocation.X - location.X;
                double dy = otherLocation.Y - location.Y;
                double dz = otherLocation.Z - location.Z;
                double distance = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
                if (distance <= MaxReviveDistance)
                {
                    nearby.Add((other, distance));
                }
            }
        }

        _pendingRevives.Add((CurrentTimeSeconds, pawnGuid, nearby));
    }

    /// <summary>Reboot counter and reboot van use of a player (from the FortPlayerState).</summary>
    private void TrackReboots(PlayerStats stats, FortPlayerState fp)
    {
        if (fp.RebootCounter is { } counter)
        {
            for (uint i = stats.LastRebootCounter; i < counter; i++)
            {
                stats.RawRebootTimes.Add(CurrentTimeSeconds);
            }

            stats.LastRebootCounter = Math.Max(stats.LastRebootCounter, counter);
        }

        if (fp.InteractingRebootVan is { } van)
        {
            bool usingVan = van.Value != 0;
            bool open = stats.RawRebootVanUse.Count > 0 && stats.RawRebootVanUse[^1].End is null;
            if (usingVan && !open)
            {
                stats.RawRebootVanUse.Add((CurrentTimeSeconds, null));
            }
            else if (!usingVan && open)
            {
                stats.RawRebootVanUse[^1] = (stats.RawRebootVanUse[^1].Start, CurrentTimeSeconds);
            }
        }
    }

    /// <summary>Damage that no player dealt, told apart by the class of the gameplay effect.</summary>
    private enum EnvironmentDamage
    {
        None,
        Fall,
        Surge,
    }

    /// <summary>Kind of damage of a gameplay effect (cached per effect class).</summary>
    private EnvironmentDamage EnvironmentDamageOf(uint? effect)
    {
        if (effect is not { } guid)
        {
            return EnvironmentDamage.None;
        }

        if (!_environmentEffectCache.TryGetValue(guid, out EnvironmentDamage kind))
        {
            kind = EnvironmentDamage.None;
            if (_netGuidCache.TryGetPathName(guid, out string? path))
            {
                if (FallDamageEffects.Any(name => path.Contains(name, StringComparison.Ordinal)))
                {
                    kind = EnvironmentDamage.Fall;
                }
                else if (path.Contains(SurgeDamageEffect, StringComparison.Ordinal))
                {
                    kind = EnvironmentDamage.Surge;
                }
            }

            _environmentEffectCache[guid] = kind;
        }

        return kind;
    }

    private void TrackFallDamage(ChannelIndex victimPawnChannel, float amount)
    {
        if (_channelGuid.TryGetValue(victimPawnChannel, out ChannelGuid victim))
        {
            _pendingFalls.Add((CurrentTimeSeconds, victim, amount));
        }
    }

    /// <summary>Stores when the pawn left the ground or landed (falling, jumping, skydiving and gliding are in the air).</summary>
    private void TrackAir(ChannelGuid pawnGuid, PlayerPawn pawn)
    {
        if (pawn.ReplicatedMovementMode is { } mode)
        {
            _pawnMovementMode[pawnGuid] = mode;
        }
        else if (pawn.bIsSkydiving is null && pawn.bIsParachuteOpen is null)
        {
            return;
        }

        byte current = _pawnMovementMode.GetValueOrDefault(pawnGuid);
        (bool skydiving, bool parachute) = _pawnInAir.GetValueOrDefault(pawnGuid);
        bool inAir = skydiving || parachute || (current & 0x7F) == FallingMovementMode || current == GlidingMovementMode;
        SetInAir(pawnGuid, inAir);
    }

    private void SetInAir(ChannelGuid pawnGuid, bool inAir)
    {
        bool known = _pawnAirChanges.TryGetValue(pawnGuid, out List<(float T, bool InAir)>? changes);
        if ((known && changes![^1].InAir == inAir) || (!known && !inAir))
        {
            return;
        }

        AddToList(_pawnAirChanges, pawnGuid, (CurrentTimeSeconds, inAir));
    }

    /// <summary>
    /// Moves edits, revives, reboots, fall damage and time in the air to the players. Needs the eliminations (a knocked player
    /// who is finished also gets up right before the elimination, that is no revive).
    /// </summary>
    private void AssignSupport(List<PlayerStats> players)
    {
        foreach (PlayerStats stats in _stats.Values)
        {
            stats.RawEdits.Clear();
            stats.RawRevivesGiven.Clear();
            stats.RawRevivesReceived.Clear();
            stats.RawRebootsGiven.Clear();
            stats.RawRebootsReceived.Clear();
            stats.RawFallDamage.Clear();
            stats.RawSurgeHits.Clear();
            stats.RawAirChanges.Clear();
        }

        foreach ((ChannelGuid pawn, ChannelGuid _) in _pawnPlayerStateGuid)
        {
            if (PlayerOfPawn(pawn) is not { } player)
            {
                continue;
            }

            player.RawEdits.AddRange(BuildEdits(_pawnEditTool.GetValueOrDefault(pawn), _pawnEditConfirms.GetValueOrDefault(pawn)));

            if (_pawnAirChanges.TryGetValue(pawn, out List<(float T, bool InAir)>? air))
            {
                player.RawAirChanges.AddRange(air);
            }
        }

        foreach ((float t, ChannelGuid pawn, float amount) in _pendingFalls)
        {
            PlayerOfPawn(pawn)?.RawFallDamage.Add((t, amount));
        }

        foreach ((float t, ChannelGuid pawn, float health, float shield) in _pendingSurges)
        {
            PlayerOfPawn(pawn)?.RawSurgeHits.Add(new SurgeHitEvent(t, health, shield));
        }

        foreach ((float t, ChannelGuid pawn, List<(ChannelGuid Pawn, double Distance)> nearby) in _pendingRevives)
        {
            if (PlayerOfPawn(pawn) is not { } revived ||
                revived.RawDeaths.Any(e => !e.IsKnock && Math.Abs(e.T - t) <= ReviveToleranceSeconds))
            {
                continue;
            }

            PlayerStats? reviver = null;
            double best = double.MaxValue;
            foreach ((ChannelGuid other, double distance) in nearby)
            {
                if (distance < best && PlayerOfPawn(other) is { } candidate && candidate != revived &&
                    candidate.TeamIndex is not null && candidate.TeamIndex == revived.TeamIndex && !IsDownedAt(candidate, t))
                {
                    reviver = candidate;
                    best = distance;
                }
            }

            ReviveEvent revive = new(t, reviver, revived);
            revived.RawRevivesReceived.Add(revive);
            reviver?.RawRevivesGiven.Add(revive);
        }

        foreach (PlayerStats rebooted in players)
        {
            foreach (float t in rebooted.RawRebootTimes)
            {
                PlayerStats? rebooter = null;
                float latestStart = float.NegativeInfinity;
                foreach (PlayerStats teammate in players)
                {
                    if (teammate == rebooted || teammate.TeamIndex is null || teammate.TeamIndex != rebooted.TeamIndex)
                    {
                        continue;
                    }

                    foreach ((float start, float? end) in teammate.RawRebootVanUse)
                    {
                        if (start <= t && (end is null || t - end <= RebootDoneSeconds) && start > latestStart)
                        {
                            rebooter = teammate;
                            latestStart = start;
                        }
                    }
                }

                RebootEvent reboot = new(t, rebooter, rebooted);
                rebooted.RawRebootsReceived.Add(reboot);
                rebooter?.RawRebootsGiven.Add(reboot);
            }
        }

        foreach (PlayerStats stats in _stats.Values)
        {
            stats.RawEdits.Sort((a, b) => a.T.CompareTo(b.T));
            stats.RawRevivesGiven.Sort((a, b) => a.T.CompareTo(b.T));
            stats.RawRebootsGiven.Sort((a, b) => a.T.CompareTo(b.T));
            stats.RawFallDamage.Sort((a, b) => a.T.CompareTo(b.T));
            stats.RawSurgeHits.Sort((a, b) => a.T.CompareTo(b.T));
            stats.RawAirChanges.Sort((a, b) => a.T.CompareTo(b.T));
        }
    }

    /// <summary>Last known knock state of the player at replay time <paramref name="t"/>.</summary>
    private static bool IsDownedAt(PlayerStats player, float t)
    {
        bool downed = false;
        foreach ((float changeT, bool isDowned) in player.RawDownedChanges)
        {
            if (changeT > t)
            {
                break;
            }

            downed = isDowned;
        }

        return downed;
    }

    /// <summary>
    /// Pairs taking out and putting away the edit tool to edits, and marks the ones that were confirmed. A confirmation without a
    /// known edit tool change is an edit of unknown duration.
    /// </summary>
    internal static List<EditEvent> BuildEdits(List<(float T, bool Editing)>? toolChanges, List<float>? confirms)
    {
        List<EditEvent> edits = [];
        List<float> open = confirms is null ? [] : [.. confirms.Order()];
        float? start = null;

        void Close(float end)
        {
            if (start is not { } s)
            {
                return;
            }

            int confirmed = open.RemoveAll(c => c >= s - SameFrameSeconds && c <= end + EditConfirmSeconds);
            edits.Add(new EditEvent(s, end - s, confirmed > 0));

            // Several edits confirmed while the tool stayed out (rare): every further confirmation is one more edit.
            for (int i = 1; i < confirmed; i++)
            {
                edits.Add(new EditEvent(s, null, true));
            }

            start = null;
        }

        foreach ((float t, bool editing) in toolChanges ?? [])
        {
            if (editing)
            {
                start ??= t;
            }
            else
            {
                Close(t);
            }
        }

        // Still editing at the end of the recording: only a confirmed edit counts.
        if (start is { } last && open.Any(c => c >= last - SameFrameSeconds))
        {
            Close(open.Max());
        }

        foreach (float confirm in open.Where(c => start is null || c < start - SameFrameSeconds))
        {
            edits.Add(new EditEvent(confirm, null, true));
        }

        return edits;
    }
}
