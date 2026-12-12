namespace MoreFortniteReplayDecompression.Scoring;

/// <summary>
/// Points of a tournament: points per placement and per elimination. The replay does not contain them (they come from the
/// tournament's rules), so the app passes them in, see <see cref="Export.ReplayExport.ScoreTeam"/>.
/// <para>
/// Example, a squads cash cup: <c>new ScoringRules { PlacementPoints = [60, 50, 45, 40, 35, 30, 27, 24, 21, 18, 15, 12, 9, 6, 3], PointsPerElimination = 1 }</c>
/// </para>
/// <para>
/// With a cap on eliminations (2 points for each of the first 10): <c>EliminationPoints = [2, 2, 2, 2, 2, 2, 2, 2, 2, 2]</c>.
/// </para>
/// </summary>
public sealed record ScoringRules
{
    /// <summary>
    /// Points for each placement, the first entry for the 1st place, the second for the 2nd and so on (the total for that
    /// place, not the step to the next one). Places after the last entry get 0.
    /// </summary>
    public required IReadOnlyList<int> PlacementPoints { get; init; }

    /// <summary>Points for every elimination of the team, without a cap. Not used when <see cref="EliminationPoints"/> is set.</summary>
    public int PointsPerElimination { get; init; } = 1;

    /// <summary>
    /// Points for each elimination of the team, the first entry for the team's 1st elimination, the second for the 2nd and so on.
    /// Eliminations after the last entry give 0, so the list is also the cap. The entries can differ.
    /// <c>null</c> (default): <see cref="PointsPerElimination"/> for every elimination.
    /// </summary>
    public IReadOnlyList<int>? EliminationPoints { get; init; }

    /// <summary>Points for the team's <paramref name="n"/>-th elimination (1 = first), 0 after the cap.</summary>
    public int PointsForElimination(int n)
    {
        if (n < 1)
        {
            return 0;
        }

        return EliminationPoints is { } list
            ? n <= list.Count ? list[n - 1] : 0
            : PointsPerElimination;
    }

    /// <summary>Points for the first <paramref name="n"/> eliminations of the team together.</summary>
    public int PointsForEliminations(int n)
    {
        if (n < 1)
        {
            return 0;
        }

        return EliminationPoints is { } list
            ? list.Take(n).Sum()
            : n * PointsPerElimination;
    }

    /// <summary>Points for a placement (1 = winner), 0 for places without points or an unknown placement.</summary>
    public int PointsForPlacement(int? placement)
    {
        return placement is { } place && place >= 1 && place <= PlacementPoints.Count
            ? PlacementPoints[place - 1]
            : 0;
    }
}
