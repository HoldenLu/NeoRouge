using System.Text.Json;
using static Neo.Core.PlayerAction;
using Xunit;

namespace Neo.Core.Tests;

public class RunSimulationTests
{
    private static readonly ThermalEntity[] Room = [
        new("ditch", "water", "bank", 2, 4, ThermalTags.Freezable),
        new("heart", "entropy_heart", "bank", 0, 4),
        new("body", "beetle", "bank", 0, 6, ThermalTags.Cookable | ThermalTags.HeatSensitiveOrgan)
    ];
    private static readonly ActionCard[] Cards = [new("fast", 5), new("a"), new("b"), new("c"), new("d"), new("e")];
    private static readonly Transfer Absorb = new("ditch", "heart");
    private static readonly Transfer Release = new("heart", "body");
    private static readonly Transfer Quick = Absorb with { CardId = "fast" };
    private static RunSimulation RoomWith(params ScheduledEffect[] timeline) => new(Room, 42, Cards, timeline);
    private static string State(RunSimulation run) => JsonSerializer.Serialize(run.Snapshot());

    [Fact]
    public void ThreeActionsResolveSequentiallyThenRecover()
    {
        var run = RoomWith();
        var initial = run.Snapshot();
        Assert.Equal((0L, 3, 5, 1), (initial.Tick, initial.ActionPoints, initial.Hand.Count, initial.DrawCount));

        var result = run.Execute(Absorb, Release, new Wait());
        Assert.Equal(StopReason.TurnEnded, result.Stop);
        Assert.Equal((40L, 3, 3), (result.Tick, result.ActionPoints, result.CompletedSteps));
        Assert.Equal([0L, 10L, 20L], result.Events.Where(e => e.Kind == EventKind.Started).Select(e => e.Tick));
        Assert.Equal([10L, 20L, 30L], result.Events.Where(e => e.Kind == EventKind.Completed).Select(e => e.Tick));
        Assert.Equal([2, 1, 0], result.Events.Where(e => e.Kind == EventKind.Started).Select(e => e.After));
        var changes = result.Events.Where(e => e.Heat != null).SelectMany(e => e.Heat!.Changes).ToArray();
        Assert.Contains(changes, e => e.Rule == HeatRule.Freeze && e.Tick == 10);
        Assert.Contains(changes, e => e.Rule == HeatRule.Cook && e.Tick == 20);
        Assert.Contains(changes, e => e.Rule == HeatRule.DeactivateOrgan && e.Tick == 20);
        Assert.Equal(2, run.Snapshot().Entities.Sum(e => e.Heat));
        Assert.Equal(0, initial.Entities.Single(e => e.InstanceId == "body").Heat);
        Assert.Equal(5, run.Snapshot().Hand.Count);
        Assert.Equal("e", run.Snapshot().Hand[0].InstanceId);
    }

    [Fact]
    public void ObservationAndInvalidPlansNeverAdvanceTheClock()
    {
        var run = RoomWith(new ScheduledEffect(0, new WorldEffect.DamagePlayer("enemy", 1)));
        var initial = State(run);
        Assert.Empty(run.Execute(new Observe(), new Observe()).Events);
        Assert.Equal(StopReason.InvalidPlan, run.Execute().Stop);
        Assert.Equal(StopReason.InvalidPlan, run.Execute(new Wait(), new Wait(), new Wait(), new Wait()).Stop);
        Assert.Equal(StopReason.InvalidTarget, run.Execute(new Transfer("ditch", "body")).Stop);
        Assert.Equal(HeatFailure.EmptySource, run.Execute(Release).Failure);
        Assert.Equal(StopReason.CardUnavailable, run.Execute(Absorb with { CardId = "e" }).Stop);
        Assert.Equal(initial, State(run));
        var result = run.Execute(new Wait());
        Assert.Equal(9, result.HitPoints);
        Assert.Equal(0, result.Events.Single(e => e.Kind == EventKind.Damage).Tick);
    }

    [Fact]
    public void InvalidSecondStepDoesNotChargeOrStartTheThird()
    {
        var run = RoomWith();
        var result = run.Execute(Absorb, Absorb, new Wait());
        Assert.Equal(StopReason.InvalidTarget, result.Stop);
        Assert.Equal(HeatFailure.EmptySource, result.Failure);
        Assert.Equal((10L, 2, 1), (result.Tick, result.ActionPoints, result.CompletedSteps));
        Assert.Single(result.Events, e => e.Kind == EventKind.Started);
    }

    [Fact]
    public void EarlierEntriesAtTheSameTickResolveBeforePlayerInInsertionOrder()
    {
        var run = RoomWith(
            new(11, new WorldEffect.DamagePlayer("later", 1)),
            new(10, new WorldEffect.DamagePlayer("z", 1)),
            new(3, new WorldEffect.DamagePlayer("first", 2)),
            new(10, new WorldEffect.DamagePlayer("a", 3)));
        var result = run.Execute(Absorb);
        Assert.Equal(["player", "first", "z", "a", "player", "player"], result.Events.Select(e => e.SourceId));
        Assert.Equal([0L, 3L, 10L, 10L, 10L, 10L], result.Events.Select(e => e.Tick));
        Assert.Equal(4, result.HitPoints);
        Assert.Equal(11, Assert.Single(run.Snapshot().PublicTimeline).Tick);
    }

    [Fact]
    public void CardEntersPendingZoneAndDiscardsOnlyOnCompletion()
    {
        var run = RoomWith();
        var result = run.Execute(Quick);
        Assert.Equal((5L, 2, 4), (result.Tick, result.ActionPoints, result.HandCount));
        Assert.Equal([EventKind.Started, EventKind.CardPending, EventKind.HeatResolved,
            EventKind.CardDiscarded, EventKind.Completed], result.Events.Select(e => e.Kind));
        Assert.Equal([0L, 0L, 5L, 5L, 5L], result.Events.Select(e => e.Tick));
        Assert.Equal(1, run.Snapshot().DiscardCount);
        Assert.Equal(StopReason.CardUnavailable, run.Execute(Quick).Stop);
    }

    [Fact]
    public void LostTargetAtCompletionReturnsCardButSpendsTimeAndPoints()
    {
        var run = RoomWith(new ScheduledEffect(5, new WorldEffect.RemoveTarget("predator", "ditch")));
        var result = run.Execute(Quick, new Wait());
        Assert.Equal(StopReason.Interrupted, result.Stop);
        Assert.Equal(HeatFailure.UnknownSource, result.Failure);
        Assert.Equal((5L, 2, 0), (result.Tick, result.ActionPoints, result.CompletedSteps));
        Assert.Equal([EventKind.Started, EventKind.CardPending, EventKind.TargetRemoved,
            EventKind.HeatResolved, EventKind.CardReturned, EventKind.Interrupted], result.Events.Select(e => e.Kind));
        Assert.Contains(Cards[0], run.Snapshot().Hand);
        Assert.Equal(0, run.Snapshot().DiscardCount);
        Assert.DoesNotContain(run.Snapshot().Entities, e => e.InstanceId == "ditch");
    }

    [Fact]
    public void WorldTransferCanInvalidatePlayerTransferWithoutRemovingEitherEntity()
    {
        var run = RoomWith(new ScheduledEffect(4, new WorldEffect.Transfer(new("drill", "ditch", "body", 2))));
        var result = run.Execute(Absorb, new Wait());
        Assert.Equal(HeatFailure.EmptySource, result.Failure);
        Assert.Equal(StopReason.Interrupted, result.Stop);
        Assert.Equal(10, result.Tick);
        Assert.Equal(2, run.Snapshot().Entities.Single(e => e.InstanceId == "body").Heat);
        Assert.Equal(0, run.Snapshot().Entities.Single(e => e.InstanceId == "heart").Heat);
    }

    [Fact]
    public void ThreatPausesAfterCurrentStepAndAllowsFreshPlan()
    {
        var run = RoomWith(new ScheduledEffect(3, new WorldEffect.NewThreat("soldier")));
        var result = run.Execute(Absorb, Release, new Wait());
        Assert.Equal(StopReason.NewThreat, result.Stop);
        Assert.Equal((10L, 2, 1), (result.Tick, result.ActionPoints, result.CompletedSteps));
        Assert.Equal(StopReason.Completed, run.Execute(Release).Stop);
    }

    [Fact]
    public void DeathCancelsPendingEffectAndAllLaterOperations()
    {
        var run = RoomWith(new(5, new WorldEffect.DamagePlayer("enemy", 99)),
            new(5, new WorldEffect.RemoveTarget("other", "ditch")));
        var result = run.Execute(Quick, new Wait());
        Assert.Equal(StopReason.PlayerDied, result.Stop);
        Assert.Equal((5L, 0, 0), (result.Tick, result.HitPoints, result.CompletedSteps));
        Assert.Equal(EventKind.Damage, result.Events.Last().Kind);
        Assert.Equal(Cards[0], run.Snapshot().PendingCard);
        Assert.DoesNotContain(result.Events, e => e.Heat != null);
        Assert.Equal(2, run.Snapshot().Entities.Single(e => e.InstanceId == "ditch").Heat);
        var terminal = State(run);
        Assert.Equal(StopReason.PlayerDied, run.Execute(new Wait()).Stop);
        Assert.Equal(terminal, State(run));
    }

    [Fact]
    public void VoluntaryEndRunsWorldDuringRecoveryAndDrawsOnlyAvailableCards()
    {
        var run = new RunSimulation(Room, 8, [new("single")], [new(17, new WorldEffect.DamagePlayer("enemy", 2))]);
        var result = run.Execute(new Wait(), new EndTurn(), new Wait());
        Assert.Equal(StopReason.TurnEnded, result.Stop);
        Assert.Equal((20L, 3, 8, 1), (result.Tick, result.ActionPoints, result.HitPoints, result.HandCount));
        Assert.Equal([EventKind.Started, EventKind.Completed, EventKind.HandDiscarded,
            EventKind.Damage, EventKind.Recovered, EventKind.Drew], result.Events.Select(e => e.Kind));
    }

    [Fact]
    public void DeathAtRecoveryDeadlineStopsRefreshButKeepsCompletedActions()
    {
        var run = RoomWith(new ScheduledEffect(40, new WorldEffect.DamagePlayer("enemy", 10)));
        var result = run.Execute(new Wait(), new Wait(), new Wait());
        Assert.Equal(StopReason.PlayerDied, result.Stop);
        Assert.Equal(3, result.CompletedSteps);
        Assert.Equal((40L, 0, 0), (result.Tick, result.ActionPoints, result.HandCount));
        Assert.DoesNotContain(result.Events, e => e.Kind is EventKind.Drew or EventKind.Recovered);
    }

    [Fact]
    public void PreviewMatchesVisibleExecutionAndNeverConsumesTimelineOrShuffleState()
    {
        ScheduledEffect[] timeline = [new(5, new WorldEffect.DamagePlayer("enemy", 2))];
        var run = RoomWith(timeline);
        var reference = RoomWith(timeline);
        var initial = State(run);
        PlayerAction[] plan = [Quick, Release, new Wait()];
        var preview = run.Preview(plan);
        Assert.Equal(initial, State(run));
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(run.Preview(plan)));
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(run.Execute(plan)));
        reference.Execute(plan);
        Assert.Equal(State(reference), State(run));
        for (int i = 0; i < 10; i++)
        {
            run.Preview(new EndTurn());
            run.Execute(new EndTurn());
            reference.Execute(new EndTurn());
            Assert.Equal(State(reference), State(run));
            Assert.Equal(5, run.Snapshot().Hand.Distinct().Count());
        }
    }

    [Fact]
    public void LastPointInterruptionReturnsCardBeforeNormalTurnCleanup()
    {
        var run = RoomWith(new ScheduledEffect(24, new WorldEffect.RemoveTarget("enemy", "heart")));
        run.Execute(new Wait(), new Wait());
        var result = run.Execute(Quick, new Wait());
        Assert.Equal(StopReason.Interrupted, result.Stop);
        Assert.Equal(HeatFailure.UnknownTarget, result.Failure);
        Assert.Equal((35L, 3, 5, 0), (result.Tick, result.ActionPoints, result.HandCount, result.CompletedSteps));
        Assert.Equal([EventKind.CardReturned, EventKind.Interrupted, EventKind.HandDiscarded,
            EventKind.Recovered, EventKind.Drew], result.Events.TakeLast(5).Select(e => e.Kind));
        Assert.Equal(6, result.HandCount + run.Snapshot().DrawCount + run.Snapshot().DiscardCount);
    }

    [Fact]
    public void ExhaustionDoesNotAutoPlayRemainingStepsFromThePreviousHand()
    {
        var run = RoomWith();
        run.Execute(new Wait(), new Wait());
        var result = run.Execute(Absorb, Release);
        Assert.Equal(StopReason.TurnEnded, result.Stop);
        Assert.Equal((40L, 3, 1), (result.Tick, result.ActionPoints, result.CompletedSteps));
        Assert.Equal(2, run.Snapshot().Entities.Single(e => e.InstanceId == "heart").Heat);
    }

    [Fact]
    public void FixedSeedProducesKnownShuffleAfterRemainingDrawPile()
    {
        var first = RoomWith();
        var second = new RunSimulation(Room, 123456, Cards);
        first.Execute(new EndTurn());
        second.Execute(new EndTurn());
        Assert.Equal(["e", "b", "c", "d", "fast"], first.Snapshot().Hand.Select(c => c.InstanceId));
        Assert.Equal(["e", "b", "a", "c", "d"], second.Snapshot().Hand.Select(c => c.InstanceId));
    }

    [Fact]
    public void InvalidTimingAndDuplicateCardIdsFailAtSetup()
    {
        Assert.Throws<ArgumentException>(() => new RunSimulation(Room, 1, [new("a"), new("a")]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RunSimulation(Room, 1, [new("fast", 0)]));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RoomWith(new ScheduledEffect(-1, new WorldEffect.NewThreat("enemy"))));
    }

    [Fact]
    public void HiddenChoicesCannotBeInferredFromPreviewOutcomes()
    {
        var one = RoomWith(new(1, new WorldEffect.DamagePlayer("hidden", 100), false),
            new(2, new WorldEffect.DamagePlayer("visible", 1)));
        var two = RoomWith(new(3, new WorldEffect.RemoveTarget("other", "ditch"), false),
            new(2, new WorldEffect.DamagePlayer("visible", 1)));
        var preview = one.Preview(Quick, Release);
        Assert.True(preview.Uncertain);
        Assert.Equal(9, preview.HitPoints);
        Assert.Equal(StopReason.Completed, preview.Stop);
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(two.Preview(Quick, Release)));
        Assert.DoesNotContain("hidden", JsonSerializer.Serialize(preview));
        Assert.Single(one.Snapshot().PublicTimeline);
        Assert.Equal(StopReason.PlayerDied, one.Execute(Quick, Release).Stop);
        Assert.Equal(StopReason.Interrupted, two.Execute(Quick, Release).Stop);
    }
}
