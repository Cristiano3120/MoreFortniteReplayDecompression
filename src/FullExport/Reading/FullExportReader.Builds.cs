using System.Text.RegularExpressions;
using FortniteReplayReader.Models.NetFieldExports.Builds;
using MoreFortniteReplayDecompression.Players;
using MoreFortniteReplayDecompression.StronglyTypedIds;
using Unreal.Core.Models;

namespace MoreFortniteReplayDecompression.Reading;

public sealed partial class FullExportReader
{
    /// <summary>Class name of a player built piece: material letter (W, S, M) and piece type, for example <c>PBWA_S1_Solid_C</c>.</summary>
    private static readonly Regex BuildArchetype = new(@"PBWA_(?<material>[WSM])\d_(?<piece>\w+?)_C$", RegexOptions.Compiled);

    /// <summary>Only pawns at most this far away from a new piece (cm) can have built it.</summary>
    private const double MaxBuildDistance = 2000;

    /// <summary>A tool that was put away at most this many seconds before the piece appeared still counts as held.</summary>
    private const float ToolSwitchToleranceSeconds = 0.3f;

    /// <summary>Weapon changes in the same frame as the piece are read after it; changes this close after the piece still count.</summary>
    private const float SameFrameToolSeconds = 0.02f;

    /// <summary>A predicted piece exists at most this many seconds until the server's piece replaces it (usually one round trip).</summary>
    private const float MaxPredictionSeconds = 1f;

    /// <summary>The predicted piece disappears in the same frame as the server's piece appears.</summary>
    private const float PredictionReplacedSeconds = 0.02f;

    /// <summary>A predicted piece is at most this far away (cm) from the server's piece.</summary>
    private const double PredictionDistance = 60;

    /// <summary>The shapes a player places. Every other shape (window, arch, half floor, ...) is made by an edit.</summary>
    private static readonly HashSet<string> PlacedPieces = ["Solid", "Floor", "StairW", "RoofC"];

    /// <summary>What a pawn held: the building tool, the editing tool or anything else.</summary>
    private enum HeldTool
    {
        Other,
        Build,
        Edit,
    }

    private sealed record PendingBuild(float T, int? Team, BuildMaterial Material, string Piece, FVector? Location, List<(ChannelGuid Pawn, double Distance)> NearbyPawns);

    /// <summary>An open build actor. <c>Built</c>: it sent that it is under construction, so it is a piece of the server.</summary>
    private sealed record BuildChannel(float OpenedAt, BuildMaterial Material, string Piece, FVector? Location)
    {
        public bool Built { get; set; }
    }

    /// <summary>A piece the recording client showed before the server confirmed it, and when it was replaced.</summary>
    private sealed record PredictedBuild(float ReplacedAt, BuildMaterial Material, string Piece, FVector Location);

    /// <summary>
    /// The client of the replay owner shows an own piece at once and replaces it when the server's piece arrives. The replay contains
    /// both: the predicted piece is a short-lived build actor that is never under construction. Only the owner's pieces have one.
    /// </summary>
    private void CloseBuildChannel(ChannelIndex channelIndex)
    {
        if (_buildChannels.Remove(channelIndex, out BuildChannel? build) && !build.Built && build.Location is { } location &&
            CurrentTimeSeconds - build.OpenedAt <= MaxPredictionSeconds)
        {
            _predictedBuilds.Add(new PredictedBuild(CurrentTimeSeconds, build.Material, build.Piece, location));
        }
    }

    /// <summary>Remembers material, piece type and location of a build actor when its channel opens.</summary>
    private void RegisterBuildChannel(ChannelIndex channelIndex, string? archetype, FVector? location)
    {
        _buildChannels.Remove(channelIndex);

        if (!_settings.TrackBuilds || archetype is null)
        {
            return;
        }

        System.Text.RegularExpressions.Match match = BuildArchetype.Match(archetype);
        if (!match.Success)
        {
            return;
        }

        BuildMaterial material = match.Groups["material"].Value switch
        {
            "W" => BuildMaterial.Wood,
            "S" => BuildMaterial.Stone,
            _ => BuildMaterial.Metal,
        };

        _buildChannels[channelIndex] = new BuildChannel(CurrentTimeSeconds, material, match.Groups["piece"].Value, location);
    }

    /// <summary>
    /// Stores a new piece. Only the first update of a build actor counts, and only if the piece is still under construction
    /// (pieces that only become relevant later were built before). Edits also create a new piece under construction;
    /// they are told apart in <see cref="AssignBuilds"/> by the tool the pawns held, so here the pawns close to the piece are stored.
    /// </summary>
    private void TrackBuild(ChannelIndex channelIndex, PlayerBuild build)
    {
        if (!_buildChannels.TryGetValue(channelIndex, out BuildChannel? info) ||
            !_channelGuid.TryGetValue(channelIndex, out ChannelGuid buildGuid) ||
            !_seenBuilds.Add(buildGuid))
        {
            return;
        }

        if (build.bUnderConstruction != true && build.bIsInitiallyBuilding != true)
        {
            return;
        }

        info.Built = true;

        List<(ChannelGuid Pawn, double Distance)> nearby = [];
        if (info.Location is { } location)
        {
            foreach ((ChannelGuid pawnGuid, FVector pawnLocation) in _pawnCurrentLocation)
            {
                if (!_liveGuidChannel.ContainsKey(pawnGuid))
                {
                    continue;
                }

                double dx = pawnLocation.X - location.X;
                double dy = pawnLocation.Y - location.Y;
                double dz = pawnLocation.Z - location.Z;
                double distance = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
                if (distance <= MaxBuildDistance)
                {
                    nearby.Add((pawnGuid, distance));
                }
            }
        }

        _pendingBuilds.Add(new PendingBuild(CurrentTimeSeconds, build.TeamIndex, info.Material, info.Piece, info.Location, nearby));
    }

    /// <summary>Stores which kind of tool the pawn switched to (every weapon change, also to a non-tool).</summary>
    private void TrackToolChange(ChannelGuid pawnGuid, uint weaponGuid)
    {
        if (_settings.TrackBuilds)
        {
            AddToList(_pawnToolChanges, pawnGuid, (CurrentTimeSeconds, ToolOfWeapon(weaponGuid)));
        }
    }

    private HeldTool ToolOfWeapon(uint weaponGuid)
    {
        string? archetype = _guidArchetype.GetValueOrDefault(new ChannelGuid(weaponGuid));
        if (archetype is null)
        {
            return HeldTool.Other;
        }

        if (archetype.Contains("BuildingTool", StringComparison.Ordinal))
        {
            return HeldTool.Build;
        }

        return archetype.Contains("EditingTool", StringComparison.Ordinal)
            ? HeldTool.Edit
            : HeldTool.Other;
    }

    /// <summary>
    /// Tool the pawn held when a piece appeared at replay time <paramref name="t"/>. Changes in the same frame count
    /// (the pawn update is often read after the piece). If the pawn had just put a tool away, that tool counts:
    /// a piece is placed and the weapon switched in the same moment.
    /// </summary>
    private HeldTool ToolAt(ChannelGuid pawnGuid, float t)
    {
        if (!_pawnToolChanges.TryGetValue(pawnGuid, out List<(float T, HeldTool Tool)>? changes))
        {
            return HeldTool.Other;
        }

        int index = changes.FindLastIndex(c => c.T <= t + SameFrameToolSeconds);
        if (index < 0)
        {
            return HeldTool.Other;
        }

        (float changedAt, HeldTool tool) = changes[index];
        if (tool != HeldTool.Other || index == 0 || t - changedAt > ToolSwitchToleranceSeconds)
        {
            return tool;
        }

        return changes[index - 1].Tool;
    }

    /// <summary>
    /// Gives every new piece to its builder. The replay does not name them, but the pieces of the replay owner replace a predicted
    /// piece (see <see cref="CloseBuildChannel"/>), which matches Epic's own count of used materials almost exactly.
    /// The other pieces go to the pawn of the piece's team that held the building tool, the nearest one if there are several.
    /// A piece without a teammate holding the building tool and every shape that only an edit makes is not counted.
    /// </summary>
    private void AssignBuilds()
    {
        foreach (PlayerStats stats in _stats.Values)
        {
            stats.RawBuilds.Clear();
        }

        PlayerStats? owner = _stats.Values.FirstOrDefault(p => p.IsReplayOwner);

        // Server replays (and maybe other versions) have no predicted pieces: there the owner is treated like everyone else.
        bool ownerPredicts = false;
        HashSet<PendingBuild> ownBuilds = [];
        if (owner is not null)
        {
            List<PredictedBuild> predictions = [.. _predictedBuilds];
            foreach (PendingBuild build in _pendingBuilds)
            {
                if ((build.Team is null || build.Team == owner.TeamIndex) && TakePrediction(predictions, build))
                {
                    ownBuilds.Add(build);
                }
            }

            ownerPredicts = ownBuilds.Count > 0;
        }

        foreach (PendingBuild build in _pendingBuilds)
        {
            if (ownBuilds.Contains(build))
            {
                owner!.RawBuilds.Add(new BuildEvent(build.T, build.Material, build.Piece, build.Location));
                continue;
            }

            if (!PlacedPieces.Contains(build.Piece))
            {
                continue;
            }

            PlayerStats? builder = null;
            double best = double.MaxValue;

            foreach ((ChannelGuid pawn, double distance) in build.NearbyPawns)
            {
                PlayerStats? player = PlayerOfPawn(pawn);
                if (player is null || (build.Team is not null && player.TeamIndex != build.Team) || (ownerPredicts && player == owner))
                {
                    continue;
                }

                if (distance < best && ToolAt(pawn, build.T) == HeldTool.Build)
                {
                    builder = player;
                    best = distance;
                }
            }

            if (builder is not null)
            {
                builder.RawBuilds.Add(new BuildEvent(build.T, build.Material, build.Piece, build.Location));
            }
        }
    }

    /// <summary>Finds the predicted piece that <paramref name="build"/> replaced and removes it, so that it is only used once.</summary>
    private static bool TakePrediction(List<PredictedBuild> predictions, PendingBuild build)
    {
        if (build.Location is not { } location)
        {
            return false;
        }

        int index = predictions.FindIndex(p =>
            Math.Abs(p.ReplacedAt - build.T) <= PredictionReplacedSeconds && p.Material == build.Material && p.Piece == build.Piece &&
            Math.Abs(p.Location.X - location.X) <= PredictionDistance && Math.Abs(p.Location.Y - location.Y) <= PredictionDistance &&
            Math.Abs(p.Location.Z - location.Z) <= PredictionDistance);
        if (index < 0)
        {
            return false;
        }

        predictions.RemoveAt(index);
        return true;
    }
}
