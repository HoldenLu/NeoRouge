using static Neo.Core.PlayerAction;
using Xunit;

namespace Neo.Core.Tests;

public class ControllerTests
{
    private static readonly Transfer Disable = new("heart", "chip");
    private static readonly Detach DetachChip = new("chip");

    private static RunSimulation Create(ScheduledEffect[]? timeline = null, HeatReaction[]? reactions = null) =>
        new([
            new("heart", "heart", "home", 2, 4),
            new("chip", "control", "station", 0, 4),
            new("tank", "container", "home", 4, 6),
            new("sink", "container", "home", 0, 6)
        ], 12, timeline: timeline, reactions: reactions,
            room: new("station", [("home", "station")], Soldier: new("guard", "chip")));

    [Fact]
    public void OverheatCancelsAttackThenCoolsAndRestartsExactlyTwentyTicksLater()
    {
        var run = Create();
        Assert.Equal(StopReason.InvalidTarget, run.Execute(DetachChip).Stop);
        var result = run.Execute(Disable);
        Assert.False(result.Room!.Soldier!.Online);
        Assert.Equal("guard", result.Room.Soldier.AttachedTo);
        Assert.Equal(30, result.Room.Soldier.RestartTick);
        Assert.Contains(result.Events, e => e.Kind == EventKind.AttackCancelled);
        Assert.DoesNotContain(run.Snapshot().PublicTimeline, e => e.Effect is WorldEffect.ForcedAttack);
        Assert.Equal(10, run.Execute(new Wait()).HitPoints);
        var wake = run.Execute(new Wait());
        Assert.Equal(30, Assert.Single(wake.Events, e => e.Kind == EventKind.Restarted).Tick);
        Assert.True(wake.Room!.Soldier!.Online);
        Assert.Equal(0, run.Snapshot().Entities.Single(e => e.InstanceId == "chip").Heat);
        Assert.Equal(8, run.Execute(new Wait()).HitPoints);
    }

    [Fact]
    public void DetachmentIsPermanentAcrossOldTimerAndMultipleTurns()
    {
        var run = Create();
        var result = run.Execute(Disable, DetachChip, new Wait());
        Assert.Contains(result.Events, e => e.Kind == EventKind.Released && e.Tick == 20);
        Assert.DoesNotContain(result.Events, e => e.Kind == EventKind.Restarted);
        Assert.Equal(StopReason.InvalidTarget, run.Execute(DetachChip).Stop);
        var later = run.Execute(new Wait(), new Wait(), new Wait());
        Assert.True(later.Room!.Soldier!.Released);
        Assert.Null(later.Room.Soldier.AttachedTo);
        Assert.False(later.Room.Soldier.Online);
        Assert.Equal(10, later.HitPoints);
        Assert.Empty(run.Snapshot().PublicTimeline);
    }

    [Fact]
    public void DetachThatFinishesAtOldRestartDeadlineIsTooLate()
    {
        var run = Create();
        var result = run.Execute(Disable, new Wait(), DetachChip);
        Assert.Equal(StopReason.Interrupted, result.Stop);
        Assert.True(result.Room!.Soldier!.Online);
        Assert.False(result.Room.Soldier.Released);
        Assert.DoesNotContain(result.Events, e => e.Kind == EventKind.Released);
    }

    [Fact]
    public void SecondShutdownInvalidatesEarlierCoolingAsWellAsRestart()
    {
        var run = Create([
            new(1, new WorldEffect.Transfer(new("pump", "tank", "chip", 2))),
            new(4, new WorldEffect.Transfer(new("pump", "chip", "sink", 2))),
            new(6, new WorldEffect.Transfer(new("pump", "tank", "chip", 2)))
        ]);
        var result = run.Execute(new Wait(), new Wait(), new Wait());
        Assert.Equal(2, result.Room!.Soldier!.ShutdownNumber);
        Assert.Equal(26, Assert.Single(result.Events, e => e.Kind == EventKind.Restarted).Tick);
        Assert.Equal(26, Assert.Single(result.Events, e => e.Heat?.Command.Flow == HeatFlow.Cooling).Tick);
        Assert.Equal(46, Assert.Single(run.Snapshot().PublicTimeline).Tick);
    }

    [Fact]
    public void ChainedHeatCanDisableWithoutDirectPlayerTargeting()
    {
        var run = Create(reactions: [new("sink", HeatRule.Deposit, new("pump", "tank", "chip", 2))]);
        var result = run.Execute(new Transfer("heart", "sink"), DetachChip);
        Assert.True(result.Room!.Soldier!.Released);
        Assert.Contains(result.Events, e => e.Kind == EventKind.Shutdown && e.Tick == 10);
        Assert.Equal(10, result.HitPoints);
    }

    [Fact]
    public void SameTickAttackAlreadyQueuedCanFireBeforeShutdown()
    {
        var run = Create();
        var result = run.Execute(new Wait(), Disable);
        Assert.Equal(8, result.HitPoints);
        Assert.Equal([EventKind.Damage, EventKind.Shutdown], result.Events
            .Where(e => e.Kind is EventKind.Damage or EventKind.Shutdown).Select(e => e.Kind));
        Assert.Equal(20, result.Tick);
    }
}
