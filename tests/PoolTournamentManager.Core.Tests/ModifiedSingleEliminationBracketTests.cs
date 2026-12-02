using PoolTournamentManager.Core.Entities;
using PoolTournamentManager.Core.Enums;
using PoolTournamentManager.Core.Services;

namespace PoolTournamentManager.Core.Tests;

public class ModifiedSingleEliminationBracketTests
{
    private readonly BracketGenerationService _service = new();

    private static Tournament BuildTournament(int entrantCount)
    {
        var tournament = new Tournament { Name = "Test", Format = TournamentFormat.ModifiedSingleElimination };
        for (var i = 1; i <= entrantCount; i++)
        {
            tournament.Entrants.Add(new TournamentEntrant { TournamentId = tournament.Id, PlayerId = Guid.NewGuid() });
        }
        return tournament;
    }

    private static BracketNode Node(Tournament tournament, BracketSide side, int roundNumber, int position) =>
        tournament.Bracket!.Nodes.Single(n => n.Side == side && n.RoundNumber == roundNumber && n.PositionInRound == position);

    /// <summary>Plays the node's currently-scheduled match, always crowning Player1 the winner -
    /// round 1 is a random draw by design, so these tests assert on bracket wiring/shape (who
    /// advances/is eliminated structurally), not on which specific entrant wins.</summary>
    private IReadOnlyList<Match> PlayNode(Tournament tournament, BracketNode node)
    {
        var match = node.Match!;
        match.Status = MatchStatus.InProgress;
        return _service.RecordMatchResult(tournament, match, 7, 3);
    }

    [Theory]
    [InlineData(1)]  // below the 6-entrant floor
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(9)]  // a second bracket couldn't reach 6
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(17)] // a third bracket couldn't reach 6 (9-11 and 17 are the only invalid counts >= 6)
    public void GenerateModifiedSingleElimination_ThrowsForCountsThatCannotSplitIntoBracketsOfSixToEight(int entrantCount)
    {
        Assert.False(BracketGenerationService.IsValidModifiedSingleEliminationCount(entrantCount));
        var tournament = BuildTournament(entrantCount);
        Assert.Throws<InvalidOperationException>(() => _service.GenerateModifiedSingleElimination(tournament));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(12)]
    [InlineData(16)]
    [InlineData(18)]
    [InlineData(24)]
    public void IsValidModifiedSingleEliminationCount_AcceptsCountsThatSplitIntoBracketsOfSixToEight(int entrantCount)
    {
        Assert.True(BracketGenerationService.IsValidModifiedSingleEliminationCount(entrantCount));
    }

    [Theory]
    [InlineData(6, new[] { 6 })]
    [InlineData(7, new[] { 7 })]
    [InlineData(8, new[] { 8 })]
    [InlineData(12, new[] { 6, 6 })]
    [InlineData(15, new[] { 8, 7 })]
    [InlineData(16, new[] { 8, 8 })]
    [InlineData(18, new[] { 6, 6, 6 })]
    [InlineData(20, new[] { 7, 7, 6 })]
    [InlineData(24, new[] { 8, 8, 8 })]
    [InlineData(32, new[] { 8, 8, 8, 8 })] // one qualifying winner per grouping of 8
    public void ModifiedSingleEliminationPodSizes_SplitsEvenlyAcrossFewestPods(int entrantCount, int[] expected)
    {
        Assert.Equal(expected, BracketGenerationService.ModifiedSingleEliminationPodSizes(entrantCount));
        Assert.All(expected, size => Assert.InRange(size, 6, 8));
    }

    /// <summary>Plays every scheduled match (crowning Player1) until the tournament ends. Byes are
    /// already Completed, so they're skipped naturally.</summary>
    private void PlayOut(Tournament tournament)
    {
        for (var guard = 0; guard < 2000 && tournament.Status != TournamentStatus.Completed; guard++)
        {
            var match = tournament.Matches.FirstOrDefault(m => m.Status == MatchStatus.Scheduled);
            if (match is null)
            {
                break;
            }
            match.Status = MatchStatus.InProgress;
            _service.RecordMatchResult(tournament, match, 7, 3);
        }
    }

    /// <summary>The APA prints match numbers in its slots, and a director scoring off that chart needs
    /// the same numbers in the app: 1-4 are round 1, 5-6 the first-round losers' consolation, 7-8
    /// round 2, 9-10 the crossed drops, 11-12 the semifinals and 13 the bracket final.</summary>
    [Fact]
    public void ApaMatchNumbers_FollowThePrintedThirteenMatchBoard()
    {
        var tournament = BuildTournament(8);
        var bracket = _service.GenerateModifiedSingleElimination(tournament);

        int? Number(BracketSide side, int round, int position) =>
            BracketGenerationService.ApaMatchNumber(bracket, Node(tournament, side, round, position));

        Assert.Equal(1, Number(BracketSide.Winners, 1, 0));
        Assert.Equal(4, Number(BracketSide.Winners, 1, 3));
        Assert.Equal(5, Number(BracketSide.Losers, 1, 0));
        Assert.Equal(6, Number(BracketSide.Losers, 1, 1));
        Assert.Equal(7, Number(BracketSide.Winners, 2, 0));
        Assert.Equal(8, Number(BracketSide.Winners, 2, 1));
        Assert.Equal(9, Number(BracketSide.Losers, 2, 0));
        Assert.Equal(10, Number(BracketSide.Losers, 2, 1));
        Assert.Equal(11, Number(BracketSide.Final, 1, 0));
        Assert.Equal(12, Number(BracketSide.Final, 1, 1));
        Assert.Equal(13, Number(BracketSide.Final, 2, 0));

        // Every printed number is used exactly once within a grouping of 8.
        var numbers = tournament.Bracket!.Nodes
            .Select(n => BracketGenerationService.ApaMatchNumber(bracket, n))
            .ToList();
        Assert.All(numbers, n => Assert.NotNull(n));
        Assert.Equal(Enumerable.Range(1, 13), numbers.Select(n => n!.Value).OrderBy(n => n));
    }

    [Fact]
    public void ApaMatchNumbers_RestartInEachGroupingAndAreNullForOtherFormats()
    {
        var tournament = BuildTournament(16);
        var bracket = _service.GenerateModifiedSingleElimination(tournament);

        // The second grouping is its own printed board, so its numbers restart at 1.
        Assert.Equal(1, BracketGenerationService.ApaMatchNumber(bracket, Node(tournament, BracketSide.Winners, 1, 4)));
        Assert.Equal(5, BracketGenerationService.ApaMatchNumber(bracket, Node(tournament, BracketSide.Losers, 1, 2)));
        Assert.Equal(13, BracketGenerationService.ApaMatchNumber(bracket, Node(tournament, BracketSide.Final, 2, 1)));

        // Only the modified board is numbered, and a missing bracket/node answers null rather
        // than throwing.
        var single = new Tournament { Name = "Single", Format = TournamentFormat.SingleElimination };
        for (var i = 0; i < 8; i++)
        {
            single.Entrants.Add(new TournamentEntrant { TournamentId = single.Id, PlayerId = Guid.NewGuid() });
        }
        _service.GenerateSingleElimination(single);
        Assert.All(single.Bracket!.Nodes, n => Assert.Null(BracketGenerationService.ApaMatchNumber(single.Bracket, n)));
        Assert.Null(BracketGenerationService.ApaMatchNumber(null, null));
    }

    /// <summary>Each grouping of 8 is its own board, so the match numbers restart and a sixteen-entrant
    /// field has two "match 10" slots. The pod index is what tells them apart.</summary>
    [Fact]
    public void ApaPodIndex_SplitsAMultiGroupingBoardByItsGrouping()
    {
        var single = BuildTournament(8);
        var singleBracket = _service.GenerateModifiedSingleElimination(single);
        Assert.Equal(1, BracketGenerationService.ApaPodCount(singleBracket));
        Assert.All(singleBracket.Nodes, n => Assert.Equal(1, BracketGenerationService.ApaPodIndex(singleBracket, n)));

        var field = BuildTournament(16);
        var bracket = _service.GenerateModifiedSingleElimination(field);
        Assert.Equal(2, BracketGenerationService.ApaPodCount(bracket));

        // Round 1's first four lanes are the first grouping, the next four the second.
        for (var position = 0; position < 8; position++)
        {
            var node = Node(field, BracketSide.Winners, 1, position);
            Assert.Equal((position / 4) + 1, BracketGenerationService.ApaPodIndex(bracket, node));
        }

        // Each grouping is a complete thirteen-match board with its own bracket final.
        var groupings = field.Bracket!.Nodes
            .GroupBy(n => BracketGenerationService.ApaPodIndex(bracket, n))
            .OrderBy(g => g.Key)
            .ToList();
        Assert.Equal(new int?[] { 1, 2 }, groupings.Select(g => g.Key));
        Assert.All(groupings, g => Assert.Equal(13, g.Count()));
        Assert.Equal(
            new int?[] { 1, 2 },
            field.Bracket.Nodes
                .Where(n => n.Side == BracketSide.Final && n.RoundNumber == 2)
                .OrderBy(n => n.PositionInRound)
                .Select(n => BracketGenerationService.ApaPodIndex(bracket, n)));
    }

    /// <summary>A partial board seeds its byes rather than shuffling entrants: a 6- or 7-entrant
    /// pod fills the same 8 slots and leaves the spare ones empty, placed by the standard seed
    /// chart so the byes land in different first-round matches. That is what stops one entrant
    /// coasting twice - a bye in round 1 and another in Winners Round 2 - and it is why a short
    /// pod can still promise everyone two real matches.</summary>
    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    public void PartialPod_SpreadsItsByesAcrossFirstRoundMatches(int entrantCount)
    {
        var tournament = BuildTournament(entrantCount);
        _service.GenerateModifiedSingleElimination(tournament);

        var round1 = tournament.Bracket!.Nodes
            .Where(n => n.Side == BracketSide.Winners && n.RoundNumber == 1)
            .OrderBy(n => n.PositionInRound)
            .ToList();
        Assert.Equal(4, round1.Count); // always an 8-slot ladder, however full it is

        var byeNodes = round1.Where(n => n.Match is { IsBye: true }).ToList();
        Assert.Equal(8 - entrantCount, byeNodes.Count);

        // Each bye feeds a different Winners-Round-2 match, so no second-round match is a
        // walkover and no entrant gets two of them.
        Assert.Equal(byeNodes.Count, byeNodes.Select(n => n.FeedsIntoWinnerNodeId).Distinct().Count());

        // Play the real first-round matches: every second-round match must then have two players,
        // which is only true because the byes are spread across different halves.
        PlayScheduled(tournament, BracketSide.Winners, 1);
        var winnersRound2 = tournament.Bracket!.Nodes
            .Where(n => n.Side == BracketSide.Winners && n.RoundNumber == 2)
            .ToList();
        Assert.All(winnersRound2, n => Assert.NotNull(n.Match!.Player2EntrantId));

        // And the short board still runs to exactly one qualifying winner.
        PlayOut(tournament);
        Assert.Equal(TournamentStatus.Completed, tournament.Status);
        Assert.Single(PrizePayoutService.ComputeQualifiers(tournament));
    }

    /// <summary>Plays every scheduled match in one round of one side, skipping byes (a bye match is
    /// created already Completed, so it is never scheduled).</summary>
    private void PlayScheduled(Tournament tournament, BracketSide side, int roundNumber)
    {
        foreach (var node in tournament.Bracket!.Nodes
                     .Where(n => n.Side == side && n.RoundNumber == roundNumber)
                     .OrderBy(n => n.PositionInRound)
                     .ToList())
        {
            if (node.Match is not { Status: MatchStatus.Scheduled } match)
            {
                continue;
            }

            match.Status = MatchStatus.InProgress;
            _service.RecordMatchResult(tournament, match, 7, 3);
        }
    }

    /// <summary>The entrant who lost a match, whether it was played or a bye (a bye has no loser).</summary>
    private static Guid? LoserOf(Match match) =>
        match.WinnerEntrantId == match.Player1EntrantId ? match.Player2EntrantId : match.Player1EntrantId;

    [Theory]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    [InlineData(15)]
    [InlineData(18)]
    [InlineData(20)]
    [InlineData(22)]
    [InlineData(24)]
    [InlineData(30)]
    [InlineData(32)]
    public void GenerateModifiedSingleElimination_MultiBracket_PlaysToCompletionWithOneWinnerPerBracket(int entrantCount)
    {
        var tournament = BuildTournament(entrantCount);
        _service.GenerateModifiedSingleElimination(tournament);

        var expectedPods = BracketGenerationService.ModifiedSingleEliminationPodSizes(entrantCount).Length;

        // Every pod contributes 2 Final Four nodes (Final round 1) and exactly one terminal
        // Bracket Final (Final round 2 with no onward winner feed).
        Assert.Equal(expectedPods * 2, tournament.Bracket!.Nodes.Count(n => n.Side == BracketSide.Final && n.RoundNumber == 1));
        var championNodes = tournament.Bracket!.Nodes
            .Where(n => n.Side == BracketSide.Final && n.FeedsIntoWinnerNodeId is null)
            .ToList();
        Assert.Equal(expectedPods, championNodes.Count);

        PlayOut(tournament);

        Assert.Equal(TournamentStatus.Completed, tournament.Status);
        Assert.DoesNotContain(tournament.Matches, m => m.Status == MatchStatus.Scheduled);

        // One winner per independent bracket - no cross-pod stage merges them into a single champion.
        // That winner is the qualification this format produces: a grouping of 8 yields exactly one
        // qualified entrant, so 16 gives two, 24 gives three and 32 gives four.
        Assert.Equal(expectedPods, PrizePayoutService.ComputeQualifiers(tournament).Count);
        Assert.Equal((int)Math.Ceiling(entrantCount / 8.0), expectedPods);
    }

    [Fact]
    public void GenerateModifiedSingleElimination_Size8_CreatesExpectedNodeShapeAndRandomDraw()
    {
        var tournament = BuildTournament(8);
        var bracket = _service.GenerateModifiedSingleElimination(tournament);

        Assert.Equal(BracketKind.ModifiedSingleElimination, bracket.Kind);
        Assert.Equal(6, bracket.Nodes.Count(n => n.Side == BracketSide.Winners)); // R1 (4) + WB R2 (2)
        Assert.Equal(4, bracket.Nodes.Count(n => n.Side == BracketSide.Losers));  // LB R1 (2) + LB R2 (2)
        Assert.Equal(3, bracket.Nodes.Count(n => n.Side == BracketSide.Final));   // Final Four (2) + Bracket Final (1)
        Assert.Equal(4, tournament.Matches.Count); // only round 1 materializes up front

        // Round 1 is a random draw, not a rating seed, but SeedNumber still records the draw order.
        Assert.Equal(Enumerable.Range(1, 8), tournament.Entrants.Select(e => e.SeedNumber!.Value).OrderBy(n => n));
    }

    [Fact]
    public void PlayThroughSize8Pod_MatchesOfficialThirteenMatchDiagram()
    {
        var tournament = BuildTournament(8);
        _service.GenerateModifiedSingleElimination(tournament);

        // Round 1: 4 matches. Their losers drop to Losers Round 1, winners to Winners Round 2.
        foreach (var node in Enumerable.Range(0, 4).Select(i => Node(tournament, BracketSide.Winners, 1, i)))
        {
            PlayNode(tournament, node);
        }
        Assert.Equal(8, tournament.Matches.Count); // +2 Losers Round 1, +2 Winners Round 2

        // Losers Round 1: a loss here eliminates outright - no further match for these players.
        foreach (var node in Enumerable.Range(0, 2).Select(i => Node(tournament, BracketSide.Losers, 1, i)))
        {
            PlayNode(tournament, node);
        }
        Assert.Equal(8, tournament.Matches.Count); // Losers Round 2 still needs Winners Round 2's losers too

        // Winners Round 2: winners are still undefeated; losers drop to Losers Round 2.
        foreach (var node in Enumerable.Range(0, 2).Select(i => Node(tournament, BracketSide.Winners, 2, i)))
        {
            PlayNode(tournament, node);
        }
        Assert.Equal(10, tournament.Matches.Count); // Losers Round 2 (2) now materializes

        // Losers Round 2 ("receiving"): a loss here eliminates outright.
        foreach (var node in Enumerable.Range(0, 2).Select(i => Node(tournament, BracketSide.Losers, 2, i)))
        {
            PlayNode(tournament, node);
        }
        Assert.Equal(12, tournament.Matches.Count); // Final Four (2) now materializes

        // Final Four: from here on it's single elimination, no more drops.
        foreach (var node in Enumerable.Range(0, 2).Select(i => Node(tournament, BracketSide.Final, 1, i)))
        {
            PlayNode(tournament, node);
        }
        Assert.Equal(13, tournament.Matches.Count); // the Final now materializes
        Assert.Equal(TournamentStatus.NotStarted, tournament.Status);

        // Final: sudden death, no bracket-reset decider.
        PlayNode(tournament, Node(tournament, BracketSide.Final, 2, 0));

        Assert.Equal(TournamentStatus.Completed, tournament.Status);
        Assert.Equal(13, tournament.Matches.Count); // matches the official APA 13-match diagram
        Assert.DoesNotContain(tournament.Bracket!.Nodes, n => n.IsGrandFinalReset);
    }

    /// <summary>The APA board crosses the drop: on its printed 13-match diagram the two
    /// Losers-Round-2 matches are "W of 5 v L of 8" (match 9) and "W of 6 v L of 7" (match 10),
    /// so a Winners-Round-2 loser meets the OPPOSITE half's consolation survivor rather than the
    /// one from their own round-1 match. Same-lane pairing would schedule an immediate rematch.
    /// Run at 8 (a full board) and at 7 (the same board with one bye), because a bye auto-advances
    /// a slot and can quietly change which entrant lands in which consolation match.
    /// </summary>
    [Theory]
    [InlineData(8)]
    [InlineData(7)]
    public void CrossesTheSecondRoundDrops_LikeTheApaBoard(int entrantCount)
    {
        var tournament = BuildTournament(entrantCount);
        _service.GenerateModifiedSingleElimination(tournament);

        // The wiring first, because it is the same whether or not a bye filled a slot: the
        // receiving match at each lane takes W of its own half's consolation match and L of the
        // other half's winners match - never L of its own.
        for (var i = 0; i < 2; i++)
        {
            var receiving = Node(tournament, BracketSide.Losers, 2, i);
            Assert.Equal(receiving.Id, Node(tournament, BracketSide.Losers, 1, i).FeedsIntoWinnerNodeId);
            Assert.Equal(receiving.Id, Node(tournament, BracketSide.Winners, 2, 1 - i).FeedsIntoLoserNodeId);
            Assert.NotEqual(receiving.Id, Node(tournament, BracketSide.Winners, 2, i).FeedsIntoLoserNodeId);
        }

        PlayScheduled(tournament, BracketSide.Winners, 1);
        PlayScheduled(tournament, BracketSide.Losers, 1);
        PlayScheduled(tournament, BracketSide.Winners, 2);

        var losersRound1 = Enumerable.Range(0, 2)
            .Select(i => Node(tournament, BracketSide.Losers, 1, i))
            .ToList();
        var winnersRound2 = Enumerable.Range(0, 2)
            .Select(i => Node(tournament, BracketSide.Winners, 2, i))
            .ToList();

        // Read the occupants off the matches rather than assuming a slot: with a bye, a
        // consolation survivor may have arrived through a completed bye match instead of a win.
        var consolationWinners = losersRound1.Select(n => n.Match!.WinnerEntrantId).ToList();
        var dropped = winnersRound2.Select(n => LoserOf(n.Match!)).ToList();

        var firstReceiving = Node(tournament, BracketSide.Losers, 2, 0).Match!;
        var secondReceiving = Node(tournament, BracketSide.Losers, 2, 1).Match!;

        // Match 9: W of 5 against L of 8 - the top half's survivor meets the bottom half's loser.
        Assert.Equal(
            new HashSet<Guid?> { consolationWinners[0], dropped[1] },
            new HashSet<Guid?> { firstReceiving.Player1EntrantId, firstReceiving.Player2EntrantId });

        // Match 10: W of 6 against L of 7.
        Assert.Equal(
            new HashSet<Guid?> { consolationWinners[1], dropped[0] },
            new HashSet<Guid?> { secondReceiving.Player1EntrantId, secondReceiving.Player2EntrantId });

        // The un-crossed pairing (each survivor against their own half's loser) must not appear.
        Assert.DoesNotContain(dropped[0], new[] { firstReceiving.Player1EntrantId, firstReceiving.Player2EntrantId });
        Assert.DoesNotContain(dropped[1], new[] { secondReceiving.Player1EntrantId, secondReceiving.Player2EntrantId });

        // And the crossed board still plays out to exactly one champion, byes and all.
        PlayOut(tournament);
        Assert.Equal(TournamentStatus.Completed, tournament.Status);
        Assert.Single(PrizePayoutService.ComputeQualifiers(tournament));
    }

    [Fact]
    public void PlayThrough16Entrants_TwoIndependentBrackets_EachCrownsItsOwnWinner()
    {
        var tournament = BuildTournament(16);
        _service.GenerateModifiedSingleElimination(tournament);

        Assert.Equal(8, tournament.Matches.Count); // both pods' Round 1 (4 each) materialize up front

        // Each pod is a fully independent bracket: no cross-pod nodes exist. Its Final side is just
        // its own Final Four (round 1) and its single Bracket Final (round 2, position = podIndex).
        Assert.Equal(4, tournament.Bracket!.Nodes.Count(n => n.Side == BracketSide.Final && n.RoundNumber == 1)); // 2 per pod
        Assert.Equal(2, tournament.Bracket!.Nodes.Count(n => n.Side == BracketSide.Final && n.RoundNumber == 2)); // 1 per pod
        Assert.Empty(tournament.Bracket!.Nodes.Where(n => n.Side == BracketSide.Final && n.RoundNumber > 2)); // no cross-pod stage

        // Plays a whole pod, right through its Bracket Final, crowning that bracket's one winner.
        void PlayPodFully(int podIndex)
        {
            foreach (var node in Enumerable.Range(podIndex * 4, 4).Select(i => Node(tournament, BracketSide.Winners, 1, i)))
            {
                PlayNode(tournament, node);
            }
            foreach (var node in Enumerable.Range(podIndex * 2, 2).Select(i => Node(tournament, BracketSide.Losers, 1, i)))
            {
                PlayNode(tournament, node);
            }
            foreach (var node in Enumerable.Range(podIndex * 2, 2).Select(i => Node(tournament, BracketSide.Winners, 2, i)))
            {
                PlayNode(tournament, node);
            }
            foreach (var node in Enumerable.Range(podIndex * 2, 2).Select(i => Node(tournament, BracketSide.Losers, 2, i)))
            {
                PlayNode(tournament, node);
            }
            foreach (var node in Enumerable.Range(podIndex * 2, 2).Select(i => Node(tournament, BracketSide.Final, 1, i)))
            {
                PlayNode(tournament, node);
            }
            PlayNode(tournament, Node(tournament, BracketSide.Final, 2, podIndex)); // Bracket Final
        }

        PlayPodFully(0);
        // Pod 0 is fully decided (its own 13-match diagram) but pod 1 hasn't been touched, so the
        // tournament is NOT complete - a bracket finishing early doesn't end it. The count is 17:
        // pod 0's 13 matches plus pod 1's 4 round-1 matches, which materialized up front.
        Assert.Equal(17, tournament.Matches.Count);
        Assert.NotEqual(TournamentStatus.Completed, tournament.Status);

        PlayPodFully(1);

        // Both brackets done: 13 matches each, no cross-pod matches at all.
        Assert.Equal(26, tournament.Matches.Count);
        Assert.Equal(TournamentStatus.Completed, tournament.Status);

        // Two co-equal winners, one per bracket, in bracket order.
        var qualifiers = PrizePayoutService.ComputeQualifiers(tournament);
        Assert.Equal(2, qualifiers.Count);
        Assert.Equal(2, qualifiers.Select(q => q.Id).Distinct().Count());
    }
}
