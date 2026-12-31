using static Neo.Core.PlayerAction;
using Xunit;

namespace Neo.Core.Tests;

public class BodyTests
{
    private static RunSimulation Create(int foodHeat = 0, int hp = 6, ScheduledEffect[]? timeline = null) =>
        new([
            new("heart", "heart", "bank", 0, 4),
            new("drill", "container", "bank", 6, 6),
            new("body", "beetle", "bank", foodHeat, 6, ThermalTags.Cookable | ThermalTags.HeatSensitiveOrgan)
        ], 85, timeline: timeline, room: new("bank", []), hitPoints: hp);

    [Theory]
    [InlineData(0, 6, 7)]
    [InlineData(2, 6, 9)]
    [InlineData(3, 9, 10)]
    public void EatExactlyOnceAndClampNutrition(int heat, int initial, int expected)
    {
        var run = Create(heat, initial);
        var result = run.Execute(new Eat("body"), new Eat("body"));
        Assert.Equal(StopReason.InvalidTarget, result.Stop);
        Assert.Equal((10L, 2, expected), (result.Tick, result.ActionPoints, result.HitPoints));
        Assert.Single(result.Events, e => e.Kind == EventKind.Ate);
        Assert.Equal(StopReason.InvalidTarget, run.Execute(new Harvest("body")).Stop);
    }

    [Fact]
    public void CharredFoodAndInactiveOrgansAreRejected()
    {
        var run = Create(4);
        Assert.Equal(StopReason.InvalidTarget, run.Execute(new Eat("body")).Stop);
        Assert.Equal(StopReason.InvalidTarget, run.Execute(new Harvest("body")).Stop);
        Assert.Equal(StopReason.InvalidTarget, run.Execute(new Implant()).Stop);
        Assert.Equal(0, run.Snapshot().Tick);
    }

    [Fact]
    public void HeatingDuringHarvestDestroysActivityBeforeCompletion()
    {
        var run = Create(timeline: [new(5, new WorldEffect.Transfer(new("heater", "drill", "body", 2)))]);
        var result = run.Execute(new Harvest("body"), new Implant());
        Assert.Equal(StopReason.Interrupted, result.Stop);
        Assert.Null(result.Room!.Organ);
        Assert.Equal(2, result.ActionPoints);
        Assert.Equal(StopReason.InvalidTarget, run.Execute(new Harvest("body")).Stop);
    }

    [Fact]
    public void HarvestBeforeCookingPreservesOrganAndImplantTradesAbsorptionForProtection()
    {
        var run = Create(timeline: [
            new(12, new WorldEffect.Transfer(new("heater", "drill", "body", 2))),
            new(15, new WorldEffect.DamagePlayer("heat", 1, true)),
            new(23, new WorldEffect.DamagePlayer("heat", 1, true)),
            new(25, new WorldEffect.DamagePlayer("heat", 3, true)),
            new(28, new WorldEffect.DamagePlayer("claw", 1))
        ]);
        var first = run.Execute(new Harvest("body"));
        Assert.Equal(new OrganState("body", false), first.Room!.Organ);
        Assert.Equal(StopReason.InvalidTarget, run.Execute(new Harvest("body")).Stop);
        var result = run.Execute(new Implant(), new Transfer("drill", "heart"));
        Assert.True(result.Room!.Organ!.Implanted);
        Assert.Equal([1, 0, 2, 1], result.Events.Where(e => e.Kind == EventKind.Damage).Select(e => e.Before - e.After));
        Assert.Equal(1, run.Snapshot().Entities.Single(e => e.InstanceId == "heart").Heat);
        var food = run.Snapshot().Entities.Single(e => e.InstanceId == "body");
        Assert.Equal(CookingStage.Cooked, food.Cooking);
        Assert.False(food.OrganInactive);
        Assert.False(food.HasActiveOrgan);
        Assert.Equal(StopReason.InvalidTarget, run.Execute(new Implant()).Stop);
        Assert.Equal(5, run.Execute(new Eat("body")).HitPoints);
        Assert.True(run.Snapshot().Room!.Organ!.Implanted);
    }
}
