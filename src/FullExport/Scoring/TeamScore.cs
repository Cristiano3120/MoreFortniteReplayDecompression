using MoreFortniteReplayDecompression.Players;

namespace MoreFortniteReplayDecompression.Scoring;

/// <summary>Tournament points of one team in one match, calculated with <see cref="ScoringRules"/>.</summary>
public sealed class TeamScore
{
    public int? TeamIndex { get; init; }

    /// <summary>Placement of the team (1 = winner), <c>null</c> if unknown.</summary>
    public int? Placement { get; init; }

    /// <summary>Points for <see cref="Placement"/>.</summary>
    public int PlacementPoints { get; init; }

    /// <summary>
    /// Eliminations of the team that count for the tournament: the team kill score of the replay without eliminations credited after
    /// the whole team was eliminated (Epic does not count those).
    /// </summary>
    public int Eliminations { get; init; }

    /// <summary>Points for <see cref="Eliminations"/> (<see cref="ScoringRules.PointsForEliminations"/>, so with the cap).</summary>
    public int EliminationPoints { get; init; }

    /// <summary>All points of the team in this match.</summary>
    public int Points => PlacementPoints + EliminationPoints;

    /// <summary>The players of the team with their own share.</summary>
    public required IReadOnlyList<PlayerScore> Players { get; init; }
}

/// <summary>Points one player of a team got in one match.</summary>
public sealed class PlayerScore
{
    public required PlayerStats Player { get; init; }

    /// <summary>Eliminations credited to this player (<see cref="PlayerStats.Eliminations"/>).</summary>
    public int Eliminations { get; init; }

    /// <summary>
    /// Points of this player's eliminations. Every elimination of the team is numbered in time order and gets the points of its
    /// number (<see cref="ScoringRules.PointsForElimination"/>), so eliminations after the cap give 0.
    /// </summary>
    public int EliminationPoints { get; init; }

    /// <summary>
    /// Placement points the team got while this player was alive (not eliminated, or rebooted again; knocked counts as alive):
    /// the points of every step up in placement because another team was eliminated meanwhile. A player who survives to the end
    /// gets all of <see cref="TeamScore.PlacementPoints"/>.
    /// </summary>
    public int AlivePlacementPoints { get; init; }

    /// <summary>
    /// Eliminations credited to this player while alive. Leaves out eliminations credited after the player was eliminated
    /// (a teammate finished one of the player's knocks).
    /// </summary>
    public int AliveEliminations { get; init; }

    /// <summary>Points of <see cref="AliveEliminations"/>, counted like <see cref="EliminationPoints"/>.</summary>
    public int AliveEliminationPoints { get; init; }

    /// <summary>All points the player got while alive: <see cref="AlivePlacementPoints"/> + <see cref="AliveEliminationPoints"/>.</summary>
    public int AlivePoints => AlivePlacementPoints + AliveEliminationPoints;

    /// <summary>
    /// Everything this player got while being the only one of the team still standing: the other players were eliminated or
    /// knocked down. Each team that was eliminated meanwhile moved the team one place up, and the points of that step count here,
    /// as do eliminations credited to this player meanwhile.
    /// </summary>
    public required IReadOnlyList<SoloClutchEvent> SoloClutchEvents { get; init; }

    /// <summary>Placement points of <see cref="SoloClutchEvents"/>.</summary>
    public int SoloClutchPlacementPoints => SoloClutchEvents.Sum(e => e.PlacementPoints);

    /// <summary>Eliminations of <see cref="SoloClutchEvents"/>.</summary>
    public int SoloClutchEliminations => SoloClutchEvents.Count(e => e.Eliminated is not null);

    /// <summary>Elimination points of <see cref="SoloClutchEvents"/>.</summary>
    public int SoloClutchEliminationPoints => SoloClutchEvents.Sum(e => e.EliminationPoints);

    /// <summary>All points of <see cref="SoloClutchEvents"/>.</summary>
    public int SoloClutchPoints => SoloClutchPlacementPoints + SoloClutchEliminationPoints;
}

/// <summary>Points a player got while being the only one of the team still standing (see <see cref="PlayerScore.SoloClutchEvents"/>).</summary>
public sealed class SoloClutchEvent
{
    /// <summary>Replay time in seconds since the start of the recording.</summary>
    public float T { get; init; }

    /// <summary>
    /// Another team was eliminated: the placement of this player's team after that, for example 11 when the team on the 12th
    /// place was eliminated. <c>null</c> for an elimination.
    /// </summary>
    public int? NewPlacement { get; init; }

    /// <summary>The player this player eliminated, <c>null</c> when another team was eliminated.</summary>
    public PlayerStats? Eliminated { get; init; }

    /// <summary>Placement points of the step to <see cref="NewPlacement"/> (0 if both places give the same points).</summary>
    public int PlacementPoints { get; init; }

    /// <summary>Points for <see cref="Eliminated"/>, 0 when the elimination is after the cap (<see cref="ScoringRules.EliminationPoints"/>).</summary>
    public int EliminationPoints { get; init; }

    public int Points => PlacementPoints + EliminationPoints;
}
