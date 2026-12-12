using MoreFortniteReplayDecompression.Players;

namespace MoreFortniteReplayDecompression.Scoring;

/// <summary>
/// Calculates the tournament points of a team from data that is read anyway (placements, team kill score, kill feed, knocks,
/// positions), so it costs no read time.
/// </summary>
internal static class TeamScorer
{
    /// <summary>
    /// Position samples this many seconds after an elimination still belong to the dying pawn; a later sample means the player
    /// was rebooted (a reboot takes much longer than that).
    /// </summary>
    private const float RebootMinSeconds = 3f;

    /// <summary>Kill feed entries this close after an elimination belong to the same death.</summary>
    private const float SameDeathSeconds = 0.5f;

    public static TeamScore Score(PlayerStats player, IEnumerable<PlayerStats> allPlayers, ScoringRules rules)
    {
        List<PlayerStats> everyone = allPlayers.ToList();
        List<PlayerStats> team = player.TeamIndex is { } teamIndex
            ? everyone.Where(p => p.TeamIndex == teamIndex).ToList()
            : [player];

        int? placement = team.Min(p => p.Placement);
        Dictionary<PlayerStats, List<(float From, float To)>> dead = team.ToDictionary(p => p, DeadIntervals);

        // Eliminations credited after the whole team was eliminated (an enemy the last player knocked bleeds out or is finished
        // later) are in the server's kill score but Epic does not count them for the tournament.
        float? teamOut = team.Max(LastElimination) is { } last && team.All(p => IsDead(last, dead[p])) ? last : null;
        List<EliminationEvent> teamEliminations = [.. team.SelectMany(p => p.EliminationEvents).Where(e => !e.IsKnock).OrderBy(e => e.T)];
        int lateEliminations = teamOut is { } teamEnd ? teamEliminations.Count(e => e.T > teamEnd) : 0;
        int eliminations = Math.Max(0, (team.Max(p => (int?)p.TeamKills) ?? teamEliminations.Count) - lateEliminations);
        PlayerStats? SoloAt(float t)
        {
            PlayerStats? standing = null;
            foreach (PlayerStats p in team)
            {
                if (IsStanding(p, t, dead[p]))
                {
                    if (standing is not null)
                    {
                        return null;
                    }

                    standing = p;
                }
            }

            return standing;
        }

        // Number the eliminations of the team in time order: the n-th gets the points of the n-th elimination, so the cap of the
        // rules applies. The team's kill score is the total; kill feed entries beyond it and after the team was out give nothing.
        Dictionary<EliminationEvent, int> eliminationPoints = [];
        int number = 0;
        foreach (EliminationEvent elimination in teamEliminations)
        {
            number++;
            bool counts = number <= eliminations && (teamOut is not { } end || elimination.T <= end);
            eliminationPoints[elimination] = counts ? rules.PointsForElimination(number) : 0;
        }

        Dictionary<PlayerStats, List<SoloClutchEvent>> clutch = team.ToDictionary(p => p, _ => new List<SoloClutchEvent>());
        Dictionary<PlayerStats, int> alivePlacementPoints = team.ToDictionary(p => p, _ => 0);

        // Every team that is placed behind this team was eliminated before it. When the team on place q goes out, this team moves
        // from place q to q - 1. A client replay only knows the placements of those teams, the better ones are still alive then.
        if (placement is { } ownPlacement)
        {
            IEnumerable<IGrouping<int?, PlayerStats>> otherTeams = everyone
                .Where(p => p.TeamIndex is not null && p.TeamIndex != player.TeamIndex)
                .GroupBy(p => p.TeamIndex);

            foreach (IGrouping<int?, PlayerStats> other in otherTeams)
            {
                if (other.Min(p => p.Placement) is not { } otherPlacement || otherPlacement <= ownPlacement)
                {
                    continue;
                }

                int stepPoints = rules.PointsForPlacement(otherPlacement - 1) - rules.PointsForPlacement(otherPlacement);

                // The last eliminated member is the moment the team went out. A team without any elimination left the match
                // (usually before the bus): everyone of this team was still alive then.
                float? outTime = other.Max(LastElimination);
                foreach (PlayerStats p in team)
                {
                    if (outTime is not { } t || !IsDead(t, dead[p]))
                    {
                        alivePlacementPoints[p] += stepPoints;
                    }
                }

                if (outTime is { } time && SoloAt(time) is { } solo)
                {
                    clutch[solo].Add(new SoloClutchEvent
                    {
                        T = time,
                        NewPlacement = otherPlacement - 1,
                        PlacementPoints = stepPoints,
                    });
                }
            }
        }

        foreach (PlayerStats p in team)
        {
            foreach (EliminationEvent elimination in p.EliminationEvents)
            {
                if (!elimination.IsKnock && SoloAt(elimination.T) == p)
                {
                    clutch[p].Add(new SoloClutchEvent
                    {
                        T = elimination.T,
                        Eliminated = elimination.Eliminated,
                        EliminationPoints = eliminationPoints[elimination],
                    });
                }
            }
        }

        return new TeamScore
        {
            TeamIndex = player.TeamIndex,
            Placement = placement,
            PlacementPoints = rules.PointsForPlacement(placement),
            Eliminations = eliminations,
            EliminationPoints = rules.PointsForEliminations(eliminations),
            Players = team.Select(p => new PlayerScore
            {
                Player = p,
                Eliminations = EliminationCount(p),
                EliminationPoints = p.EliminationEvents.Where(e => !e.IsKnock).Sum(e => eliminationPoints[e]),
                SoloClutchEvents = clutch[p].OrderBy(e => e.T).ToList(),
                AlivePlacementPoints = alivePlacementPoints[p],
                AliveEliminations = p.EliminationEvents.Count(e => !e.IsKnock && !IsDead(e.T, dead[p])),
                AliveEliminationPoints = p.EliminationEvents.Where(e => !e.IsKnock && !IsDead(e.T, dead[p])).Sum(e => eliminationPoints[e]),
            }).ToList(),
        };
    }

    /// <summary>Same as <see cref="PlayerStats.Eliminations"/>.</summary>
    private static int EliminationCount(PlayerStats player) => player.EliminationEvents.Count(e => !e.IsKnock);

    /// <summary>
    /// Time of the last elimination of the player, <c>null</c> if never eliminated. Unlike <see cref="PlayerStats.DeathTime"/> also
    /// set for a player who was rebooted afterwards.
    /// </summary>
    private static float? LastElimination(PlayerStats player) => player.DeathEvents.LastOrDefault(e => !e.IsKnock)?.T;

    /// <summary>Standing: neither eliminated (and not yet rebooted) nor knocked down.</summary>
    private static bool IsStanding(PlayerStats player, float t, List<(float From, float To)> dead)
    {
        return !IsDead(t, dead) && !player.IsDowned(t);
    }

    /// <summary>Eliminated and not yet rebooted at replay time <paramref name="t"/>. A knocked player is still alive.</summary>
    private static bool IsDead(float t, List<(float From, float To)> dead)
    {
        foreach ((float from, float to) in dead)
        {
            if (t >= from && t < to)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// From each elimination of the player until the reboot (or forever). The replay has no reboot event; the first sign of life
    /// afterwards marks it: a new pawn position, a knock of the player or by the player, or the next elimination.
    /// Eliminations credited to the player after the death are no sign of life (a teammate finished one of the player's knocks).
    /// </summary>
    private static List<(float From, float To)> DeadIntervals(PlayerStats player)
    {
        List<(float From, float To)> dead = [];
        foreach (EliminationEvent death in player.DeathEvents)
        {
            if (death.IsKnock)
            {
                continue;
            }

            float from = death.T;
            float to = float.MaxValue;
            foreach (PositionSample sample in player.Positions)
            {
                if (sample.T > from + RebootMinSeconds)
                {
                    to = sample.T;
                    break;
                }
            }

            foreach (DownedInterval downed in player.DownedIntervals)
            {
                if (downed.Start > from && downed.Start < to)
                {
                    to = downed.Start;
                }
            }

            foreach (EliminationEvent other in player.DeathEvents)
            {
                if (other.T > from + SameDeathSeconds && other.T < to)
                {
                    to = other.T;
                }
            }

            foreach (EliminationEvent knock in player.EliminationEvents)
            {
                if (knock.IsKnock && knock.T > from && knock.T < to)
                {
                    to = knock.T;
                }
            }

            dead.Add((from, to));
        }

        return dead;
    }
}
