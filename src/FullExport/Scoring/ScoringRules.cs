namespace MoreFortniteReplayDecompression.Scoring;

/// <summary>
/// Points of a tournament: points per placement and per elimination. The replay does not contain them (they come from the
/// tournament's rules), so the app passes them in, see <see cref="Export.ReplayExport.ScoreTeam"/>.
/// <para>
/// Example, a squads cash cup: <c>new ScoringRules { PlacementPoints = [60, 50, 45, 40, 35, 30, 27, 24, 21, 18, 15, 12, 9, 6, 3], PointsPerElimination = 1 }</c>
/// </para>
/// </summary>
public sealed record ScoringRules
{
    /// <summary>
    /// Points for each placement, the first entry for the 1st place, the second for the 2nd and so on (the total for that
    /// place, not the step to the next one). Places after the last entry get 0.
    /// </summary>
    public required IReadOnlyList<int> PlacementPoints { get; init; }

    /// <summary>Points per elimination of the team.</summary>
    public int PointsPerElimination { get; init; } = 1;

    /// <summary>Points for a placement (1 = winner), 0 for places without points or an unknown placement.</summary>
    public int PointsForPlacement(int? placement)
    {
        return placement is { } place && place >= 1 && place <= PlacementPoints.Count
            ? PlacementPoints[place - 1]
            : 0;
    }
}
