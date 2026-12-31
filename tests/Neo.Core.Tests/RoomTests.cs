using System.Text.Json;
using static Neo.Core.PlayerAction;
using Xunit;

namespace Neo.Core.Tests;

public class RoomTests
{
    private static readonly RoomDefinition Map = new("far",
        [("home", "channel"), ("channel", "far"), ("home", "path"), ("path", "far")],
        [new("water", "home")]);

    private static RunSimulation River(int water = 2, string start = "home",
        ScheduledEffect[]? timeline = null, RoomDefinition? map = null) => new([
            new("heart", "heart", start, 0, 4),
            new("water", "ditch", "channel", water, 4, ThermalTags.Freezable),
            new("tank", "container", "far", 4, 4),
            new("stone", "rock", "channel", 0, 3)
        ], 31, timeline: timeline, room: map ?? Map);

    [Fact]
    public void InvalidDistanceBlockedRouteAndPrematureExitCostNothing()
    {
        var run = River();
        foreach (PlayerAction step in new PlayerAction[]
        {
            new Move("far"), new Move("home"), new Move("channel"), new Move("missing"),
            new Transfer("tank", "heart"), new Leave()
        })
            Assert.Equal(StopReason.InvalidTarget, run.Execute(step).Stop);
        Assert.Equal(0, run.Snapshot().Tick);
        Assert.Equal(3, run.Snapshot().ActionPoints);
        Assert.Equal("home", run.Snapshot().Room!.Position);
    }

    [Fact]
    public void FreezeThenCrossAndLeaveWithResourcesAndLivingEnemies()
    {
        var run = Cave.Create(42);
        var cross = run.Execute(new Transfer("ditch", "heart"), new Move("channel"), new Move("exit"));
        Assert.Equal("exit", cross.Room!.Position);
        Assert.Equal(3, cross.CompletedSteps);
        Assert.Equal(StopReason.InvalidTarget, run.Execute(new Transfer("drill", "heart")).Stop);
        var leave = run.Execute(new Leave(), new Wait());
        Assert.Equal(StopReason.RoomCompleted, leave.Stop);
        Assert.True(leave.Room!.Complete);
        Assert.True(leave.Room.Soldier!.Online);
        Assert.NotNull(leave.Room.Predator);
        Assert.Equal(2, run.Snapshot().Entities.Single(e => e.InstanceId == "heart").Heat);
        Assert.Equal(2, leave.ActionPoints);
        Assert.Equal(50, leave.Tick);
        Assert.Equal(StopReason.RoomCompleted, run.Execute(new Wait()).Stop);
        Assert.Equal(50, run.Snapshot().Tick);
    }

    [Fact]
    public void BypassWorksWithoutFreezingOrKilling()
    {
        var run = Cave.Create(1);
        var result = run.Execute(new Move("bypass"), new Move("exit"), new Leave());
        Assert.Equal(StopReason.RoomCompleted, result.Stop);
        Assert.Equal((30L, 0), (result.Tick, result.ActionPoints));
        Assert.False(run.Snapshot().Entities.Single(e => e.InstanceId == "ditch").IsIceBridge);
    }

    [Fact]
    public void ThawReturnsActorsToTheirOwnBankAndLooseObjectsToTemplateBank()
    {
        var run = River(0, "far", [new(15, new WorldEffect.Transfer(new("pump", "tank", "water", 1)))],
            Map with { Predator = new("hunter", "channel", ActionTicks: 30) });
        run.Execute(new Move("channel"));
        var result = run.Execute(new Wait());
        Assert.Equal("far", result.Room!.Position);
        Assert.Equal("home", result.Room.Predator!.Position);
        Assert.Equal("home", run.Snapshot().Entities.Single(e => e.InstanceId == "stone").PositionId);
        Assert.Equal(3, result.Events.Count(e => e.Kind == EventKind.Retreated));
        Assert.Equal(StopReason.InvalidTarget, run.Execute(new Move("channel")).Stop);
    }

    [Fact]
    public void ThawDuringMoveInvalidatesDestinationAndStopsQueue()
    {
        var run = River(0, timeline: [new(10, new WorldEffect.Transfer(new("pump", "tank", "water", 1)))]);
        var result = run.Execute(new Move("channel"), new Move("far"));
        Assert.Equal(StopReason.Interrupted, result.Stop);
        Assert.Equal((10L, 2, "home"), (result.Tick, result.ActionPoints, result.Room!.Position));
    }

    [Fact]
    public void LosingCarriedTargetDoesNotMovePlayerOrBreakMovement()
    {
        var run = River(start: "far", timeline: [new(6, new WorldEffect.RemoveTarget("machine", "heart"))]);
        var result = run.Execute(new Transfer("tank", "heart"), new Move("path"));
        Assert.Equal(StopReason.Interrupted, result.Stop);
        Assert.Equal(HeatFailure.UnknownTarget, result.Failure);
        Assert.Equal("far", result.Room!.Position);
        Assert.Equal("path", run.Execute(new Move("path")).Room!.Position);
    }

    [Fact]
    public void RemovedControllerCancelsAttackAndCannotRestart()
    {
        var run = new RunSimulation([
            new("heart", "heart", "base", 0, 4),
            new("chip", "control", "base", 0, 4)
        ], 9, timeline: [new(5, new WorldEffect.RemoveTarget("machine", "chip"))],
            room: new("base", [], Soldier: new("guard", "chip")));
        var result = run.Execute(new Wait(), new Wait(), new Wait());
        Assert.True(result.Room!.Soldier!.Released);
        Assert.Contains(result.Events, e => e.Kind == EventKind.AttackCancelled);
        Assert.Equal(10, result.HitPoints);
        Assert.Empty(run.Snapshot().PublicTimeline);
    }

    [Fact]
    public void InvalidSafetyBanksFailAtSetup()
    {
        Assert.Throws<ArgumentException>(() => River(map: Map with { Crossings = null }));
        Assert.Throws<ArgumentException>(() => River(map: Map with { Crossings = [new("water", "path")] }));
        Assert.Throws<ArgumentException>(() => River(start: "channel"));
    }

    [Fact]
    public void DrillGeneratesUntilFullWithAnExplicitExternalSource()
    {
        var run = Cave.Create(31);
        var result = run.Execute(new Wait(), new Wait(), new Wait());
        var gains = result.Events.Where(e => e.Heat?.Command.Flow == HeatFlow.Generation).ToArray();
        Assert.Equal([10L, 20L], gains.Select(e => e.Tick));
        Assert.All(gains, e =>
        {
            var change = Assert.Single(e.Heat!.Changes);
            Assert.Equal("environment", change.SourceId);
            Assert.Equal("drill", change.ActorId);
            Assert.Equal(1, change.After - change.Before);
        });
        Assert.Equal(6, run.Snapshot().Entities.Single(e => e.InstanceId == "drill").Heat);
    }

    [Fact]
    public void PreviewDoesNotConsumeFoodOrAdvanceTimersAndMatchesRealCave()
    {
        var run = Cave.Create(31);
        PlayerAction[] plan = [new Transfer("ditch", "heart"), new Transfer("heart", "body"), new Eat("body")];
        string initial = JsonSerializer.Serialize(run.Snapshot());
        var preview = run.Preview(plan);
        Assert.Equal(initial, JsonSerializer.Serialize(run.Snapshot()));
        Assert.Equal(JsonSerializer.Serialize(preview), JsonSerializer.Serialize(run.Execute(plan)));
        Assert.Contains(preview.Events, e => e.Kind == EventKind.Ate && e.SourceId == "player");
        Assert.Contains(preview.Events, e => e.Kind == EventKind.Missed && e.SourceId == "predator");
        Assert.DoesNotContain(run.Snapshot().Entities, e => e.InstanceId == "body");
    }

    [Fact]
    public void ChainFailureRestoresMovedPredatorEatenFoodAndScheduledEffects()
    {
        var run = new RunSimulation([
            new("heart", "heart", "home", 2, 4),
            new("tank", "tank", "home", 0, 4),
            new("meal", "corpse", "home", 0, 6, ThermalTags.Cookable)
        ], 7, reactions: [
            new("tank", HeatRule.Deposit, new("pump", "tank", "heart", 2)),
            new("heart", HeatRule.Deposit, new("pump", "heart", "tank", 2))
        ], room: new("exit", [("home", "path"), ("path", "exit")],
            Predator: new("hunter", "exit", ActionTicks: 4)));
        var initial = run.Snapshot();
        var transfer = new Transfer("heart", "tank");
        Assert.Throws<ReactionLimitException>(() => run.Execute(transfer));
        Assert.Equal(initial.Room, run.Snapshot().Room);
        Assert.Equal(initial.Entities, run.Snapshot().Entities);
        Assert.Equal(initial.PublicTimeline, run.Snapshot().PublicTimeline);
        var result = run.Execute(new Wait());
        Assert.Equal(4, Assert.Single(result.Events, e => e.Kind == EventKind.Moved).Tick);
        Assert.Equal(8, Assert.Single(result.Events, e => e.Kind == EventKind.Ate).Tick);
        Assert.Equal(58, result.Room!.Predator!.SatedUntil);
    }

    [Fact]
    public void CaveAllowsPermanentReleaseBeforeExiting()
    {
        var run = Cave.Create(42);
        PlayerAction[] rescue = [new Transfer("drill", "heart"), new Transfer("heart", "controller"), new Detach("controller")];
        var forecast = run.Preview(rescue);
        Assert.True(forecast.Room!.Soldier!.Released);
        Assert.True(run.Snapshot().Room!.Soldier!.Online);
        var actual = run.Execute(rescue);
        Assert.Equal(forecast.Room, actual.Room);
        var exit = run.Execute(new Move("bypass"), new Move("exit"), new Leave());
        Assert.Equal(StopReason.RoomCompleted, exit.Stop);
        Assert.True(exit.Room!.Soldier!.Released);
        Assert.True(exit.HitPoints > 0);
    }

    [Fact]
    public void ScheduledDuringAdvanceResolvesAfterEarlierPlayerAtSameTick()
    {
        var run = River(0, map: Map with { Predator = new("hunter", "home", ActionTicks: 5) });
        var result = run.Execute(new Move("path"));
        Assert.Equal([EventKind.Completed, EventKind.Damage, EventKind.Intent],
            result.Events.Where(e => e.Tick == 10 && e.Kind != EventKind.Moved).Select(e => e.Kind));
        Assert.Equal(6, result.HitPoints);
        Assert.All(run.Snapshot().PublicTimeline, item => Assert.True(item.Tick > result.Tick));
    }
}
