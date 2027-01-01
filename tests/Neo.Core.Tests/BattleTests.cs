using Neo.Core;
using Xunit;
using static Neo.Core.PlayerAction;

namespace Neo.Core.Tests;

public class BattleTests
{
    private static RunSimulation Duel(int interval, params Technique[] cards) =>
        RunSimulation.StartTrial(Relic.Ring, 42, [new("守卫", 10, interval, [new("刺", 3)])], cards);

    private static Play Card(RunSimulation run, string name) =>
        new(run.Snapshot().Hand.First(c => c.Skill!.Name == name).InstanceId, "wave-1-0");

    [Fact]
    public void SlowHitResolvesAfterTwoAttacks()
    {
        var run = Duel(2, new Technique("锤", 2, 5, 11));
        var result = run.Execute(Card(run, "锤"));
        Assert.Equal(new long[] { 2, 4, 5 }, result.Events.Where(e => e.Kind is EventKind.Damage or EventKind.Strike).Select(e => e.Tick));
        Assert.Equal(54, result.HitPoints);
        Assert.Equal(5, result.Events.Count(e => e.Kind == EventKind.Pulse));
        Assert.Equal(PlayMode.Exploration, result.Battle!.Mode);
        Assert.True(result.Entities!.Single().HasActiveOrgan);
        Assert.Empty(run.Snapshot().Hand);
    }

    [Fact]
    public void EqualTickKillWinsAndEarlierAttacksStillLand()
    {
        var run = Duel(1, new Technique("锤", 2, 3, 10));
        var r = run.Execute(Card(run, "锤"));
        Assert.Equal(54, r.HitPoints);
        Assert.Equal(3, r.Events.Single(e => e.Kind == EventKind.Strike).Tick);
    }

    [Fact]
    public void DeathStopsPendingCard()
    {
        var run = RunSimulation.StartTrial(Relic.Armor, 42, [new("守卫", 10, 1, [new("刺", 3)])],
            [new("锤", 2, 3, 10)], 3);
        var r = run.Execute(Card(run, "锤"));
        Assert.Equal(StopReason.PlayerDied, r.Stop);
        Assert.Equal(1, r.Tick);
        Assert.Equal(10, r.Battle!.Enemies[0].Hp);
        Assert.Equal(0, r.CompletedSteps);
    }

    [Fact]
    public void GuardExpiresAfterRecoveryAttacks()
    {
        var run = Duel(2, new Technique("盾", 1, 0, Block: 6));
        run.Execute(Card(run, "盾"));
        var r = run.Execute(new EndTurn());
        Assert.Equal(2, r.Tick);
        Assert.Equal(60, r.HitPoints);
        Assert.Equal(0, r.Battle!.Block);
        Assert.Equal(3, r.ActionPoints);
    }

    [Fact]
    public void VolleyUsesOnlyLeftMagazineAndPreviewIsIsolated()
    {
        var run = RunSimulation.StartTrial(Relic.Cannon, 42, cards:
            [.. Enumerable.Repeat(new Technique("射", 0, 0, 1, Art: Art.Shot, Barrel: -1), 4),
            new("填", 1, 2, Art: Art.Reload)]);
        var plan = run.Snapshot().Hand.Where(c => c.Skill!.Art == Art.Shot)
            .Select(c => new Play(c.InstanceId, "wave-1-0")).ToArray();
        var preview = run.Preview(plan);
        Assert.Equal(3, run.Snapshot().Battle!.Left);
        var r = run.Execute(plan);
        Assert.Equal(StopReason.CardUnavailable, r.Stop);
        Assert.Equal(0, r.Tick);
        Assert.Equal(0, r.Battle!.Left);
        Assert.Equal(3, r.Battle.Right);
        Assert.Equal(3, r.Battle.Enemies[0].Lava);
        Assert.Equal(preview.Events.Select(e => (e.Tick, e.Kind, e.After)), r.Events.Select(e => (e.Tick, e.Kind, e.After)));
        var reload = run.Execute(Card(run, "填"));
        Assert.Equal(2, reload.Tick);
        Assert.Equal(3, reload.Battle!.Left);
    }

    [Fact]
    public void CounterKillsTargetDuringWindupAndStopsQueue()
    {
        var run = RunSimulation.StartTrial(Relic.Armor, 42,
            [new("虫", 5, 1, [new("咬", 5)]), new("蜂", 6, 6, [new("刺", 2)])],
            [new("迎", 1, 0, Block: 3, Art: Art.Counter), new("劈", 1, 2, 4), new("守", 1, 1, Block: 8)]);
        var r = run.Execute(Card(run, "迎"), Card(run, "劈"), Card(run, "守"));
        Assert.Equal(StopReason.Interrupted, r.Stop);
        Assert.Equal(1, r.CompletedSteps);
        Assert.Equal(2, r.Tick);
        Assert.Equal(3, r.Battle!.Dark);
        Assert.Equal(1, r.HandCount);
        Assert.Equal(1, r.ActionPoints);
    }

    [Fact]
    public void BreakCancelsSameTickAndReschedules()
    {
        var run = RunSimulation.StartTrial(Relic.Ring, 42, Trial.Wave(4), [new("破", 1, 8, 17)]);
        var r = run.Execute(Card(run, "破"));
        Assert.Equal(60, r.HitPoints);
        Assert.Equal(16, r.Battle!.Enemies[0].Due);
        Assert.Contains(r.Events, e => e.Kind == EventKind.Broken);
    }

    [Fact]
    public void ChangeFormFeedsSwordAndResonance()
    {
        var run = Duel(8, new Technique("盾", 1, 1, Block: 2, Shape: Shape.Shield),
            new("斩", 1, 1, 3, Art: Art.Channel, Shape: Shape.Sword),
            new("连", 1, 1, 3, Shape: Shape.Sword));
        var r = run.Execute(Card(run, "盾"), Card(run, "斩"), Card(run, "连"));
        Assert.Equal(0, r.Battle!.Shards);
        Assert.Equal(0, r.Battle.Enemies[0].Hp);
    }

    [Theory]
    [InlineData(Relic.Ring)]
    [InlineData(Relic.Cannon)]
    [InlineData(Relic.Armor)]
    public void SeededCampaignIsReplayable(Relic relic)
    {
        var a = RunSimulation.StartTrial(relic, 42);
        var b = RunSimulation.StartTrial(relic, 42);
        Assert.InRange(a.Snapshot().Battle!.DeckSize, 10, 12);
        for (int i = 0; i < 6; i++)
        {
            a.Preview(new EndTurn());
            a.Execute(new EndTurn());
            b.Execute(new EndTurn());
            Assert.Equal(b.Snapshot().Hand.ToArray(), a.Snapshot().Hand.ToArray());
            Assert.Equal(b.Snapshot().HitPoints, a.Snapshot().HitPoints);
        }
    }

    [Fact]
    public void RewardsAndCorpsesPersistWithoutDuplicateClaims()
    {
        var run = Duel(3, new Technique("击", 1, 1, 10));
        run.Execute(Card(run, "击"));
        Assert.Equal(3, run.Snapshot().Battle!.Rewards.Count);
        Assert.True(run.ContinueTrial(1));
        Assert.False(run.ContinueTrial(1));
        Assert.Single(run.Snapshot().Entities);
        Assert.Equal(2, run.Snapshot().Battle!.DeckSize);
    }

    [Fact]
    public void BreakingEarlyRemovesOldPublicIntent()
    {
        var run = RunSimulation.StartTrial(Relic.Ring, 42, Trial.Wave(4), [new("破", 1, 1, 18)]);
        run.Execute(Card(run, "破"));
        Assert.Equal(9, Assert.Single(run.Snapshot().PublicTimeline).Tick);
    }

    [Fact]
    public void EqualDeadlineEnemiesActInSpawnOrderWithoutExtraTime()
    {
        Foe foe = new("虫", 10, 2, [new("咬", 2)]);
        var run = RunSimulation.StartTrial(Relic.Ring, 42, [foe, foe]);
        var r = run.Execute(new EndTurn());
        Assert.Equal(2, r.Tick);
        Assert.Equal(new[] { "wave-1-0", "wave-1-1" }, r.Events.Where(e => e.Kind == EventKind.Damage).Select(e => e.SourceId));
        Assert.All(r.Battle!.Enemies, u => Assert.Equal(4, u.Due));
    }

    [Fact]
    public void DarkEnergyReleasesOnceAndReflectionStacksWithGuard()
    {
        var run = RunSimulation.StartTrial(Relic.Armor, 42, [new("甲", 40, 2, [new("撞", 6)])],
            [new("反", 1, 1, Block: 4, Art: Art.Reflect), new("蓄", 1, 1, 1),
                new("夜", 1, 0, 1, Art: Art.Release)]);
        var r = run.Execute(Card(run, "反"), Card(run, "蓄"), Card(run, "夜"));
        Assert.Equal(0, r.Battle!.Dark);
        Assert.Equal(27, r.Battle.Enemies[0].Hp);
        Assert.Equal(58, r.HitPoints);
    }

    [Fact]
    public void AmmoAttachmentsAreLocalAndIgnitionConsumesThem()
    {
        var run = RunSimulation.StartTrial(Relic.Cannon, 42, cards:
            [new("射", 1, 0, 4, Art: Art.Shot, Barrel: 1), new("爆", 1, 1, 3, Art: Art.Ignite)]);
        var r = run.Execute(Card(run, "射"), Card(run, "爆"));
        Assert.Equal(2, r.Battle!.Right);
        Assert.Equal(3, r.Battle.Enemies[0].Hp);
        Assert.All(r.Battle.Enemies, u => Assert.Equal(0, u.Lava));
        Assert.Equal(1, r.ActionPoints);
    }

    [Fact]
    public void RetainNeverExceedsHandLimitAndFreeCardsAreFinite()
    {
        var run = Duel(100, Enumerable.Repeat(new Technique("留", 0, 0, Block: 1, Retain: true), 15).ToArray());
        run.Execute(new EndTurn());
        run.Execute(new EndTurn());
        Assert.Equal(10, run.Snapshot().Hand.Count);
        var play = Card(run, "留");
        var result = run.Execute(play, play);
        Assert.Equal(1, result.CompletedSteps);
        Assert.Equal(StopReason.CardUnavailable, result.Stop);
    }
    [Fact]
    public void HotCorpseSurvivesObservationAndNextWave()
    {
        var run = RunSimulation.StartTrial(Relic.Cannon, 42, [new("虫", 9, 4, [new("咬", 2)])],
            [new("射", 1, 0, 4, Art: Art.Shot, Barrel: -1), new("爆", 1, 1, 3, Art: Art.Ignite)]);
        Assert.Empty(run.ExplorationHand);
        var result = run.Execute(Card(run, "射"), Card(run, "爆"));
        var corpse = Assert.Single(result.Entities!);
        Assert.True(corpse.OrganInactive);
        Assert.Equal(result.Tick, run.Execute(Assert.Single(run.ExplorationHand)).Tick);
        Assert.True(run.ContinueTrial());
        Assert.Equal(corpse, Assert.Single(run.Snapshot().Entities));
        Assert.Empty(run.ExplorationHand);
    }

    [Fact]
    public void HiddenArrivalStopsAfterCommittedActionAndPreservesNextCard()
    {
        var run = RunSimulation.StartTrial(Relic.Ring, 42, cards: [new("斩", 1, 2, 2), new("守", 1, 1, Block: 4)],
            threat: new ScheduledEffect(1, new WorldEffect.NewThreat("arrival"), false));
        PlayerAction[] plan = [Card(run, "斩"), Card(run, "守")];
        var preview = run.Preview(plan);
        Assert.True(preview.Uncertain);
        Assert.DoesNotContain(preview.Events, e => e.Kind == EventKind.Threat);
        var r = run.Execute(plan);
        Assert.Equal(StopReason.NewThreat, r.Stop);
        Assert.Equal(2, r.Tick);
        Assert.Equal(1, r.CompletedSteps);
        Assert.Equal("守", Assert.Single(run.Snapshot().Hand).Skill!.Name);
    }
}
