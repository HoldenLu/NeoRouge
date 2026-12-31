using Xunit;

namespace Neo.Core.Tests;

public class ReactionTests
{
    private static readonly ThermalEntity[] Pair = [
        new("source", "tank", "room", 2, 4),
        new("heart", "heart", "room", 0, 4)
    ];
    private static readonly HeatTransfer Root = new("player", "source", "heart", 2);
    private static readonly HeatReaction[] Loop = [
        new("heart", HeatRule.Deposit, new("pump1", "heart", "source", 2)),
        new("source", HeatRule.Deposit, new("pump2", "source", "heart", 2))
    ];

    [Fact]
    public void QueueProcessesSiblingReactionsBeforeDescendantsAndSkipsNoOps()
    {
        ThermalEntity[] initial = [
            new("water", "ditch", "room", 2, 4, ThermalTags.Freezable),
            new("heart", "heart", "room", 0, 4),
            new("a", "tank", "room", 0, 4),
            new("b", "tank", "room", 0, 4),
            new("c", "tank", "room", 0, 4)
        ];
        HeatReaction[] links = [
            new("water", HeatRule.Freeze, new("first", "heart", "a", 1)),
            new("water", HeatRule.Freeze, new("second", "heart", "b", 1)),
            new("water", HeatRule.Freeze, new("empty", "heart", "b", 1)),
            new("a", HeatRule.Deposit, new("child", "a", "c", 1))
        ];
        var heat = new HeatSimulation(initial, links);
        var result = heat.Execute(new("player", "water", "heart", 2), 25);
        var deposits = result.Changes.Where(e => e.Rule == HeatRule.Deposit).ToArray();
        Assert.Equal(["player", "first", "second", "child"], deposits.Select(e => e.ActorId));
        Assert.Equal(new int?[] { null, 2, 2, 4 }, deposits.Select(e => e.TriggerIndex));
        Assert.All(result.Changes, change => Assert.Equal(25, change.Tick));
        Assert.Equal(2, initial.Sum(e => heat.Get(e.InstanceId).Heat));
        Assert.Equal(1, heat.Get("b").Heat);
        Assert.Equal(1, heat.Get("c").Heat);
    }

    [Fact]
    public void ExactlySixtyFourDerivedTransfersCanCommit()
    {
        var initial = Enumerable.Range(0, 66)
            .Select(i => new ThermalEntity($"t{i}", "tank", "room", i == 0 ? 1 : 0, 1));
        var links = Enumerable.Range(1, 64)
            .Select(i => new HeatReaction($"t{i}", HeatRule.Deposit, new("pump", $"t{i}", $"t{i + 1}", 1)));
        var heat = new HeatSimulation(initial, links);
        var result = heat.Execute(new("player", "t0", "t1", 1));
        Assert.Equal(130, result.Changes.Count);
        Assert.Equal(1, heat.Get("t65").Heat);
    }

    [Fact]
    public void InfiniteLoopRollsBackRootAndTraceReproducesFailure()
    {
        var heat = new HeatSimulation(Pair, Loop);
        var error = Assert.Throws<ReactionLimitException>(() => heat.Execute(Root, 11));
        Assert.Equal(11, error.Tick);
        Assert.Equal(Root, error.Root);
        Assert.Equal(130, error.Trace.Count);
        Assert.All(Pair, entity => Assert.Equal(entity, heat.Get(entity.InstanceId)));
        var replay = new HeatSimulation(error.Initial, error.Reactions);
        var repeated = Assert.Throws<ReactionLimitException>(() => replay.Execute(error.Root, error.Tick));
        Assert.Equal(error.Trace, repeated.Trace);
    }

    [Fact]
    public void FailureOnSecondStepPreservesFirstAndRestoresAllInterleavedState()
    {
        var run = new RunSimulation(Pair, 97, [new("card")],
            [new(14, new WorldEffect.DamagePlayer("enemy", 2))], Loop);
        var transfer = new PlayerAction.Transfer("source", "heart", "card");
        var error = Assert.Throws<ReactionLimitException>(() => run.Execute(new PlayerAction.Wait(), transfer));
        Assert.Equal(97u, error.RunSeed);
        Assert.Equal(transfer, error.Step);
        Assert.Equal(20, error.Tick);
        var stable = run.Snapshot();
        Assert.Equal((10L, 2, 10), (stable.Tick, stable.ActionPoints, stable.HitPoints));
        Assert.Null(stable.PendingCard);
        Assert.Single(stable.Hand);
        Assert.Single(stable.PublicTimeline);
        Assert.Equal(0, stable.DiscardCount);
        Assert.Equal(0, stable.Entities.Single(e => e.InstanceId == "heart").Heat);
        var previewError = Assert.Throws<ReactionLimitException>(() => run.Preview(transfer));
        Assert.Equal(error.Trace, previewError.Trace);
        var retry = run.Execute(new PlayerAction.Wait());
        Assert.Equal(8, retry.HitPoints);
        Assert.Empty(run.Snapshot().PublicTimeline);
    }

    [Fact]
    public void OverflowInWorldActionDuringRecoveryRestoresHandAndClock()
    {
        var run = new RunSimulation(Pair, 97, [new("a"), new("b")],
            [new(6, new WorldEffect.Transfer(Root))], Loop);
        var error = Assert.Throws<ReactionLimitException>(() => run.Execute(new PlayerAction.EndTurn()));
        Assert.Equal(6, error.Tick);
        Assert.Equal(0, run.Snapshot().Tick);
        Assert.Equal(2, run.Snapshot().Hand.Count);
        Assert.Equal(0, run.Snapshot().DiscardCount);
        Assert.Single(run.Snapshot().PublicTimeline);
    }

    [Fact]
    public void ScheduledReactionUsesTheSameRulePipelineAsPlayerActions()
    {
        var run = new RunSimulation(Pair, 55, timeline: [new(4, new WorldEffect.Transfer(Root))],
            reactions: [Loop[0]]);
        var result = run.Execute(new PlayerAction.Wait());
        var heat = Assert.Single(result.Events, e => e.Kind == EventKind.HeatResolved).Heat!;
        Assert.Equal(4, heat.Changes.Count);
        Assert.Equal("pump1", heat.Changes.Last().ActorId);
        Assert.All(heat.Changes, change => Assert.Equal(4, change.Tick));
        Assert.Equal(2, run.Snapshot().Entities.Single(e => e.InstanceId == "source").Heat);
    }
}
