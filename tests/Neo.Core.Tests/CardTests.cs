using static Neo.Core.PlayerAction;
using Xunit;

namespace Neo.Core.Tests;

public class CardTests
{
    [Fact]
    public void CaveHasTwoOfEachCardAndFiveOpeningCards()
    {
        var room = Cave.Create(42).Snapshot();
        Assert.Equal(5, room.Hand.Count);
        Assert.Equal(1, room.DrawCount);
        Assert.Equal(6, Cave.StartingDeck.Select(c => c.InstanceId).Distinct().Count());
        foreach (var effect in Enum.GetValues<CardEffect>())
            Assert.Equal(2, Cave.StartingDeck.Count(c => c.Effect == effect));
    }

    [Fact]
    public void BridgeTransfersDirectlyAndEnablesRescueBeforeFirstShot()
    {
        var game = Cave.Create(42);
        var save = game.Execute(new Transfer("drill", "controller", "bridge-1"), new Detach("controller"));
        Assert.Equal(20, save.Tick);
        Assert.Equal(1, save.ActionPoints);
        Assert.True(save.Room!.Soldier!.Released);
        Assert.Equal(10, save.HitPoints);
        Assert.Equal(0, game.Snapshot().Entities.Single(e => e.InstanceId == "heart").Heat);
        Assert.Equal(1, game.Snapshot().DiscardCount);
        Assert.Equal(StopReason.CardUnavailable, game.Execute(new Transfer("drill", "body", "bridge-1")).Stop);
        game.Execute(new Move("bypass"));
        var result = game.Execute(new Move("exit"), new Leave());
        Assert.Equal(StopReason.RoomCompleted, result.Stop);
        Assert.True(result.Room!.Soldier!.Released);
    }

    [Fact]
    public void QuenchCanOnlyAbsorbAndTakesFiveTicks()
    {
        var game = Cave.Create(42);
        Assert.Equal(StopReason.InvalidTarget, game.Execute(new Transfer("drill", "body", "chill-1")).Stop);
        var chill = game.Execute(new Transfer("ditch", "heart", "chill-1"));
        Assert.Equal((5L, 2, 4), (chill.Tick, chill.ActionPoints, chill.HandCount));
        Assert.True(chill.Entities!.Single(e => e.InstanceId == "ditch").IsIceBridge);
        Assert.Equal(2, chill.Entities!.Single(e => e.InstanceId == "heart").Heat);
        Assert.Equal(StopReason.InvalidTarget, game.Execute(new Transfer("heart", "body", "chill-2")).Stop);
    }

    [Theory]
    [InlineData("entrance")]
    [InlineData("bypass")]
    [InlineData("channel")]
    [InlineData("exit")]
    [InlineData("missing")]
    public void LureNeedsAnEmptyStableLanding(string destination)
    {
        var game = Cave.Create(42);
        Assert.Equal(StopReason.InvalidTarget, game.Execute(new Throw("body", destination, "lure-1")).Stop);
        Assert.Equal((0L, 3, 5), (game.Snapshot().Tick, game.Snapshot().ActionPoints, game.Snapshot().Hand.Count));
    }

    [Fact]
    public void InvalidCardAndTargetPairsCannotBypassRules()
    {
        var game = Cave.Create(42);
        Assert.Equal(StopReason.InvalidTarget, game.Execute(new Transfer("drill", "controller", "lure-1")).Stop);
        Assert.Equal(StopReason.InvalidTarget, game.Execute(new Throw("drill", "alcove", "lure-1")).Stop);
        Assert.Equal(StopReason.InvalidTarget, game.Execute(new Throw("body", "alcove", "bridge-1")).Stop);
        Assert.Equal(StopReason.CardUnavailable, game.Execute(new Throw("body", "alcove", "lure-2")).Stop);
        game.Execute(new Move("bypass"));
        Assert.Equal(StopReason.InvalidTarget, game.Execute(new Throw("body", "alcove", "lure-1")).Stop);
        Assert.Equal(StopReason.InvalidTarget, game.Execute(new Transfer("ditch", "controller", "bridge-1")).Stop);
        Assert.Equal(10, game.Snapshot().Tick);
    }

    [Fact]
    public void LureRangeIsTwoEdgesAndMovedCorpseKeepsItsState()
    {
        var game = new RunSimulation([
            new("heart", "heart", "a", 0, 4),
            new("meal", "moth", "a", 2, 6, ThermalTags.Cookable | ThermalTags.Corpse),
        ], 5, Cave.StartingDeck, room: new("d", [("a", "b"), ("b", "c"), ("c", "d")]));
        Assert.Equal(StopReason.InvalidTarget, game.Execute(new Throw("meal", "d", "lure-1")).Stop);
        var result = game.Execute(new Throw("meal", "c", "lure-1"));
        var meal = game.Snapshot().Entities.Single(e => e.InstanceId == "meal");
        Assert.Equal(("c", CookingStage.Cooked, 2), (meal.PositionId, meal.Cooking, meal.Heat));
        Assert.Equal(10, result.Tick);
        Assert.Equal("c", Assert.Single(result.Events, e => e.Kind == EventKind.Thrown).ToPosition);
    }

    [Fact]
    public void ThawDuringThrowReturnsCardWithoutMovingCorpse()
    {
        var game = new RunSimulation([
            new("heart", "heart", "bank", 2, 4),
            new("meal", "moth", "bank", 0, 6, ThermalTags.Corpse),
            new("water", "water", "ice", 0, 4, ThermalTags.Freezable)
        ], 5, Cave.StartingDeck, [new(5, new WorldEffect.Transfer(new("heater", "heart", "water", 1)))],
            room: new("bank", [("bank", "ice")], [new("water", "bank")]));
        var result = game.Execute(new Throw("meal", "ice", "lure-1"));
        Assert.Equal(StopReason.Interrupted, result.Stop);
        Assert.Equal((10L, 2, 5), (result.Tick, result.ActionPoints, result.HandCount));
        Assert.Contains(result.Events, e => e.Kind == EventKind.CardReturned && e.TargetId == "lure-1");
        Assert.Equal("bank", game.Snapshot().Entities.Single(e => e.InstanceId == "meal").PositionId);
    }

    [Fact]
    public void LureChangesNextDecisionAndAllowsEscape()
    {
        var game = Cave.Create(42);
        PlayerAction[] plan = [new Throw("body", "alcove", "lure-1"), new Move("bypass"), new Move("exit")];
        var preview = game.Preview(plan);
        Assert.Equal("entrance", game.Snapshot().Entities.Single(e => e.InstanceId == "body").PositionId);
        Assert.Equal("alcove", preview.Entities!.Single(e => e.InstanceId == "body").PositionId);
        var result = game.Execute(plan);
        Assert.Equal(preview.Room, result.Room);
        Assert.Equal("entrance", result.Room!.Predator!.Position);
        Assert.Equal(StopReason.RoomCompleted, game.Execute(new Leave()).Stop);
    }
}
