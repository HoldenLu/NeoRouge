using static Neo.Core.PlayerAction;
using Xunit;

namespace Neo.Core.Tests;

public class PredatorTests
{
    private static ThermalEntity Food(string id, string position, int heat = 0) =>
        new(id, "corpse", position, heat, 6, ThermalTags.Cookable);

    private static RunSimulation Create(IEnumerable<ThermalEntity> food, int duration = 10, int sight = 2,
        string start = "den", ScheduledEffect[]? timeline = null) =>
        new([new("heart", "heart", start, 0, 4), .. food], 11, timeline: timeline,
            room: new("den", [("den", "a"), ("den", "b"), ("a", "far"), ("remote", "island")],
                Predator: new("hunter", "den", duration, sight, HitPoints: 2)));

    private static WorldEffect.PredatorTurn Intent(RunSimulation run) =>
        Assert.Single(run.Snapshot().PublicTimeline.Select(item => item.Effect).OfType<WorldEffect.PredatorTurn>());

    [Fact]
    public void ChoosesClosestReachableFoodThenOrdinalIdRegardlessOfInputOrder()
    {
        ThermalEntity[] food = [Food("z", "a"), Food("0", "far"), Food("a", "b"),
            Food("unreachable", "remote"), Food("burnt", "den", 4)];
        var first = Create(food);
        var second = Create(food.Reverse());
        Assert.Equal(Intent(first), Intent(second));
        Assert.Equal(PredatorAction.Eat, Intent(first).Action);
        Assert.Equal("a", Intent(first).TargetId);
        first.Execute(new Wait());
        Assert.DoesNotContain(first.Snapshot().Entities, e => e.InstanceId == "a");
    }

    [Fact]
    public void FoodDrawsPredatorAwayFromVisiblePlayerAndRestoresHealth()
    {
        var run = Create([Food("bait", "far", 2)]);
        Assert.Equal(PredatorAction.Move, Intent(run).Action);
        Assert.Equal("a", Intent(run).Destination);
        var result = run.Execute(new Wait(), new Wait());
        Assert.Equal("a", result.Room!.Predator!.Position);
        Assert.Equal(5, result.Room.Predator.HitPoints);
        Assert.Equal(10, result.HitPoints);
        Assert.Equal(70, result.Room.Predator.SatedUntil);
        Assert.Equal(PredatorAction.Wake, Intent(run).Action);
        run.Execute(new Wait());
        run.Execute(new Wait(), new Wait());
        Assert.Equal(60, run.Snapshot().Tick);
        Assert.Equal(PredatorAction.Wake, Intent(run).Action);
        var wake = run.Execute(new Wait());
        Assert.Equal(70, Assert.Single(wake.Events, e => e.Kind == EventKind.Awoke).Tick);
        Assert.Equal(PredatorAction.Attack, Intent(run).Action);
        Assert.Equal(8, wake.HitPoints);
        Assert.Equal(StopReason.NewThreat, wake.Stop);
    }

    [Fact]
    public void StolenFoodMakesCommittedBiteMissInsteadOfRetargeting()
    {
        var run = Create([Food("a", "den"), Food("b", "den")], duration: 15);
        var result = run.Execute(new Eat("a"), new Wait());
        Assert.Contains(result.Events, e => e.Kind == EventKind.Missed && e.TargetId == "a");
        Assert.Single(result.Events, e => e.Kind == EventKind.Ate);
        Assert.Equal(0, result.Room!.Predator!.SatedUntil);
        Assert.Equal("b", Intent(run).TargetId);
    }

    [Fact]
    public void PlayerLosesSimultaneousFoodRaceToEarlierCommitment()
    {
        var run = Create([Food("a", "den")]);
        var result = run.Execute(new Eat("a"), new Wait());
        Assert.Equal(StopReason.Interrupted, result.Stop);
        Assert.Equal((10L, 2, 0), (result.Tick, result.ActionPoints, result.CompletedSteps));
        Assert.Equal("hunter", Assert.Single(result.Events, e => e.Kind == EventKind.Ate).SourceId);
        Assert.Equal(60, result.Room!.Predator!.SatedUntil);
    }

    [Fact]
    public void IgnoresInaccessibleFoodAndRestsOutsideSightUntilNextDecision()
    {
        var run = Create([Food("bait", "remote")], duration: 15, sight: 1, start: "far");
        Assert.Equal(PredatorAction.Rest, Intent(run).Action);
        run.Execute(new Move("a"));
        Assert.Equal(PredatorAction.Rest, Intent(run).Action);
        var first = run.Execute(new Wait(), new Wait());
        Assert.Equal(StopReason.NewThreat, first.Stop);
        Assert.Equal(20, first.Tick);
        Assert.Equal(PredatorAction.Attack, Intent(run).Action);
        Assert.Equal(8, run.Execute(new Wait()).HitPoints);
    }

    [Fact]
    public void NewlyCharredMealIsRecheckedWhenBiteCompletes()
    {
        var run = Create([Food("a", "den", 2), new ThermalEntity("tank", "tank", "den", 2, 2)],
            timeline: [new(5, new WorldEffect.Transfer(new("heater", "tank", "a", 2)))]);
        var result = run.Execute(new Wait());
        Assert.Contains(result.Events, e => e.Kind == EventKind.Missed);
        Assert.DoesNotContain(result.Events, e => e.Kind == EventKind.Ate);
        Assert.Equal(PredatorAction.Attack, Intent(run).Action);
    }
}
