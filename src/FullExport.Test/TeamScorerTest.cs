using MoreFortniteReplayDecompression.Players;
using MoreFortniteReplayDecompression.Scoring;
using MoreFortniteReplayDecompression.StronglyTypedIds;
using Unreal.Core.Models;
using Xunit;

namespace MoreFortniteReplayDecompression.Test;

/// <summary>Tournament points and solo clutch points of <see cref="TeamScorer"/>.</summary>
public class TeamScorerTest
{
    private static readonly ScoringRules Rules = new()
    {
        PlacementPoints = [60, 50, 45, 40, 35, 30, 27, 24, 21, 18, 15, 12, 9, 6, 3],
        PointsPerElimination = 1,
    };

    private readonly List<PlayerStats> _players = [];
    private int _channel;

    private PlayerStats Player(int team, int? placement, uint? teamKills = null)
    {
        PlayerStats player = new() { Channel = new ChannelIndex((uint)++_channel), TeamIndex = team, Placement = placement, TeamKills = teamKills };
        _players.Add(player);
        return player;
    }

    private static void Eliminate(PlayerStats? by, PlayerStats victim, float t, bool knock = false)
    {
        EliminationEvent e = new() { T = t, Eliminator = by, CreditedTo = by, Eliminated = victim, IsKnock = knock };
        by?.EliminationEvents.Add(e);
        victim.DeathEvents.Add(e);
    }

    private TeamScore Score(PlayerStats player) => TeamScorer.Score(player, _players, Rules);

    [Fact]
    public void TeamPointsArePlacementAndTeamEliminations()
    {
        PlayerStats a = Player(1, 2, teamKills: 9);
        PlayerStats b = Player(1, 2, teamKills: 9);
        PlayerStats enemy = Player(2, 5);
        Eliminate(a, enemy, 100);

        TeamScore score = Score(a);

        Assert.Equal(2, score.Placement);
        Assert.Equal(50, score.PlacementPoints);
        Assert.Equal(9, score.Eliminations);
        Assert.Equal(59, score.Points);
        Assert.Equal(1, score.Players.Single(p => p.Player == a).EliminationPoints);
        Assert.Equal(0, score.Players.Single(p => p.Player == b).EliminationPoints);
    }

    [Fact]
    public void PlacementAfterTheTableGivesNoPoints()
    {
        Assert.Equal(0, Score(Player(1, 16)).PlacementPoints);
        Assert.Equal(0, Rules.PointsForPlacement(null));
    }

    [Fact]
    public void TeamsEliminatedWhileAloneAreSoloClutchPoints()
    {
        PlayerStats alone = Player(1, 2);
        PlayerStats mate = Player(1, 2);
        PlayerStats third = Player(2, 3);
        PlayerStats fourth = Player(3, 4);
        PlayerStats winner = Player(4, 1);
        Eliminate(null, mate, 50);
        Eliminate(null, fourth, 40);   // out before the teammate died: no clutch
        Eliminate(null, third, 100);   // out while "alone" stood alone: 3rd -> 2nd
        Eliminate(winner, alone, 200);

        PlayerScore score = Score(alone).Players.Single(p => p.Player == alone);

        SoloClutchEvent clutch = Assert.Single(score.SoloClutchEvents);
        Assert.Equal(2, clutch.NewPlacement);
        Assert.Equal(50 - 45, score.SoloClutchPlacementPoints);
        Assert.Equal(5, score.SoloClutchPoints);
    }

    [Fact]
    public void KnockedTeammateDoesNotStandButEliminationsWhileAloneCount()
    {
        PlayerStats alone = Player(1, 1);
        PlayerStats mate = Player(1, 1);
        PlayerStats enemy = Player(2, 2);
        mate.DownedIntervals.Add(new DownedInterval(90, 120));
        Eliminate(alone, enemy, 100);  // mate knocked: solo
        Eliminate(alone, Player(3, 3), 130); // mate revived: not solo

        PlayerScore score = Score(alone).Players.Single(p => p.Player == alone);

        SoloClutchEvent clutch = Assert.Single(score.SoloClutchEvents, e => e.Eliminated is not null);
        Assert.Equal(enemy, clutch.Eliminated);
        Assert.Equal(1, score.SoloClutchEliminations);
        Assert.Equal(1, score.SoloClutchEliminationPoints);
    }

    [Fact]
    public void RebootedTeammateEndsTheSoloPhase()
    {
        PlayerStats alone = Player(1, 1);
        PlayerStats mate = Player(1, 1);
        PlayerStats early = Player(2, 3);
        PlayerStats late = Player(3, 2);
        Eliminate(null, mate, 100);
        mate.Positions.Add(new PositionSample(100.5f, new FVector(0, 0, 0))); // dying pawn, no reboot
        mate.Positions.Add(new PositionSample(200, new FVector(0, 0, 0)));    // rebooted
        Eliminate(null, early, 150);
        Eliminate(null, late, 250);

        PlayerScore score = Score(alone).Players.Single(p => p.Player == alone);

        SoloClutchEvent clutch = Assert.Single(score.SoloClutchEvents);
        Assert.Equal(150, clutch.T);
        Assert.Equal(2, clutch.NewPlacement);
    }

    [Fact]
    public void TeamsPlacedBetterOrWithoutPlacementAreIgnored()
    {
        PlayerStats alone = Player(1, 3);
        PlayerStats mate = Player(1, 3);
        Eliminate(null, mate, 10);
        Eliminate(null, Player(2, 2), 50);    // placed better: went out after this team
        Eliminate(null, Player(3, null), 60); // unknown placement (client replay: still alive)
        Eliminate(null, Player(4, 4), 70);
        PlayerStats left = Player(5, 5);       // left the match: no elimination, no time

        SoloClutchEvent clutch = Assert.Single(Score(alone).Players.Single(p => p.Player == alone).SoloClutchEvents);
        Assert.Equal(70, clutch.T);
        Assert.Equal(3, clutch.NewPlacement);
        Assert.Empty(Score(left).Players.Single().SoloClutchEvents);
    }

    [Fact]
    public void AlivePointsCountStepsAndEliminationsWhileAlive()
    {
        PlayerStats early = Player(1, 2);
        PlayerStats survivor = Player(1, 2);
        PlayerStats third = Player(2, 3);
        PlayerStats fourth = Player(3, 4);
        Player(4, 1);
        Eliminate(early, fourth, 50);          // 4th -> 3rd while both alive: 45 - 40
        Eliminate(survivor, third, 150);       // 3rd -> 2nd after "early" died: 50 - 45
        Eliminate(null, early, 100);
        early.DownedIntervals.Add(new DownedInterval(40, 60)); // knocked still counts as alive

        TeamScore score = Score(early);
        PlayerScore earlyScore = score.Players.Single(p => p.Player == early);
        PlayerScore survivorScore = score.Players.Single(p => p.Player == survivor);

        Assert.Equal(5, earlyScore.AlivePlacementPoints);
        Assert.Equal(1, earlyScore.AliveEliminations);
        Assert.Equal(6, earlyScore.AlivePoints);
        Assert.Equal(10, survivorScore.AlivePlacementPoints);
        Assert.Equal(score.PlacementPoints - 40, survivorScore.AlivePlacementPoints);
        Assert.Equal(11, survivorScore.AlivePoints);
    }

    [Fact]
    public void EliminationCreditedAfterDeathIsNotAlive()
    {
        PlayerStats player = Player(1, 1);
        PlayerStats enemy = Player(2, 2);
        Eliminate(null, player, 100);
        Eliminate(player, enemy, 101); // a teammate finished the player's knock

        PlayerScore score = Score(player).Players.Single();

        Assert.Equal(1, score.Eliminations);
        Assert.Equal(0, score.AliveEliminations);
        Assert.Equal(0, score.AlivePlacementPoints); // the 2nd place team went out after the death
    }

    [Fact]
    public void TeamThatLeftCountsForEveryone()
    {
        PlayerStats player = Player(1, 14);
        Player(2, 15); // left the match: no elimination, no time

        Assert.Equal(6 - 3, Score(player).Players.Single().AlivePlacementPoints);
    }

    [Fact]
    public void EliminationPointsListAddsUpAndCaps()
    {
        ScoringRules capped = Rules with { EliminationPoints = [2, 2, 3] };

        Assert.Equal(2, capped.PointsForElimination(1));
        Assert.Equal(3, capped.PointsForElimination(3));
        Assert.Equal(0, capped.PointsForElimination(4));
        Assert.Equal(0, capped.PointsForElimination(0));
        Assert.Equal(7, capped.PointsForEliminations(12));
        Assert.Equal(4, capped.PointsForEliminations(2));
        Assert.Equal(12, Rules.PointsForEliminations(12));
        Assert.Equal(1, Rules.PointsForElimination(50));
    }

    [Fact]
    public void EliminationsAfterTheCapGiveNothing()
    {
        ScoringRules capped = Rules with { EliminationPoints = [.. Enumerable.Repeat(2, 10)] };
        PlayerStats alone = Player(1, 1, teamKills: 12);
        PlayerStats mate = Player(1, 1, teamKills: 12);
        for (int i = 0; i < 10; i++)
        {
            Eliminate(mate, Player(10 + i, 2), 10 + i);
        }

        Eliminate(null, mate, 50);
        PlayerStats eleventh = Player(30, 2);
        Eliminate(alone, eleventh, 60);  // 11th and 12th: after the cap, also not as solo clutch
        Eliminate(alone, Player(31, 2), 70);

        TeamScore score = TeamScorer.Score(alone, _players, capped);
        PlayerScore aloneScore = score.Players.Single(p => p.Player == alone);
        PlayerScore mateScore = score.Players.Single(p => p.Player == mate);

        Assert.Equal(20, score.EliminationPoints);
        Assert.Equal(20, mateScore.EliminationPoints);
        Assert.Equal(20, mateScore.AliveEliminationPoints);
        Assert.Equal(2, aloneScore.Eliminations);
        Assert.Equal(0, aloneScore.EliminationPoints);
        Assert.Equal(0, aloneScore.AliveEliminationPoints);
        Assert.Equal(2, aloneScore.SoloClutchEliminations);
        Assert.Equal(0, aloneScore.SoloClutchEliminationPoints);
        Assert.All(aloneScore.SoloClutchEvents, e => Assert.Equal(0, e.EliminationPoints));
    }

    [Fact]
    public void KillFeedBeyondTheTeamKillScoreGivesNothing()
    {
        PlayerStats player = Player(1, 1, teamKills: 1);
        Eliminate(player, Player(2, 2), 10);
        Eliminate(player, Player(3, 3), 20);

        PlayerScore score = Score(player).Players.Single();

        Assert.Equal(1, Score(player).EliminationPoints);
        Assert.Equal(1, score.EliminationPoints);
    }

    [Fact]
    public void EliminationAfterTheTeamWasOutDoesNotCount()
    {
        PlayerStats last = Player(1, 18, teamKills: 2);
        PlayerStats mate = Player(1, 18, teamKills: 2);
        Eliminate(last, Player(2, 19), 30);
        Eliminate(null, mate, 60);
        Eliminate(null, last, 65);
        PlayerStats bledOut = Player(3, 20);
        Eliminate(last, bledOut, 66); // the enemy "last" knocked bleeds out after the team is out

        TeamScore score = Score(last);
        PlayerScore lastScore = score.Players.Single(p => p.Player == last);

        Assert.Equal(1, score.Eliminations);
        Assert.Equal(1, score.EliminationPoints);
        Assert.Equal(2, lastScore.Eliminations);
        Assert.Equal(1, lastScore.EliminationPoints);
    }
}
