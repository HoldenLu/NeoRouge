using Xunit;

namespace Neo.Core.Tests;

public class HeatSimulationTests
{
    private const ThermalTags Corpse = ThermalTags.Cookable | ThermalTags.HeatSensitiveOrgan;

    [Theory]
    [InlineData("beetle")]
    [InlineData("cave_moth")]
    public void DitchToHeartToCorpseConservesHeatAndRecordsReactions(string species)
    {
        var body = new ThermalEntity("body", species, "bank", 0, 6, Corpse);
        var world = new HeatSimulation([
            new("ditch", "water", "channel", 2, 4, ThermalTags.Freezable),
            new("heart", "entropy_heart", "bank", 0, 4),
            body, body with { InstanceId = "other" }
        ]);
        int Total() => world.Get("ditch").Heat + world.Get("heart").Heat + world.Get("body").Heat;
        Assert.Equal(2, Total());
        Assert.False(world.Get("ditch").IsIceBridge);
        Assert.True(world.Get("body").HasActiveOrgan);

        var absorb = world.Execute(HeatTransfer.Absorb("player", "ditch", "heart"), 10);
        Assert.Equal(2, absorb.Transferred);
        Assert.Equal(2, Total());
        Assert.True(world.Get("ditch").IsIceBridge);
        Assert.Equal(2, world.Get("heart").Heat);
        Assert.Equal([HeatRule.Withdraw, HeatRule.Deposit, HeatRule.Freeze], Rules(absorb));

        var release = world.Execute(HeatTransfer.Release("player", "heart", "body"), 20);
        Assert.Equal(HeatFailure.None, release.Failure);
        Assert.Equal(2, release.Transferred);
        Assert.Equal(2, Total());
        Assert.Equal(0, world.Get("heart").Heat);
        Assert.Equal(2, world.Get("body").Heat);
        Assert.Equal(CookingStage.Cooked, world.Get("body").Cooking);
        Assert.True(world.Get("body").IsEdible);
        Assert.False(world.Get("body").HasActiveOrgan);
        Assert.Equal(body with { InstanceId = "other" }, world.Get("other"));
        Assert.Equal("player", release.Command.ActorId);
        Assert.Equal([HeatRule.Withdraw, HeatRule.Deposit, HeatRule.Cook, HeatRule.DeactivateOrgan], Rules(release));
        Assert.All(release.Changes, change =>
        {
            Assert.Equal(20, change.Tick);
            Assert.Equal("heart", change.SourceId);
            Assert.False(string.IsNullOrWhiteSpace(change.Reason));
        });
        Assert.Equal("body", release.Changes[1].TargetId);
        Assert.Equal((0, 2), (release.Changes[1].Before, release.Changes[1].After));
    }

    [Theory]
    [InlineData(-1, "a", "b", HeatFailure.NegativeAmount)]
    [InlineData(0, "a", "b", HeatFailure.ZeroAmount)]
    [InlineData(1, "a", "a", HeatFailure.SameEntity)]
    [InlineData(1, "missing", "b", HeatFailure.UnknownSource)]
    [InlineData(1, "a", "missing", HeatFailure.UnknownTarget)]
    [InlineData(1, "b", "a", HeatFailure.EmptySource)]
    [InlineData(1, "a", "full", HeatFailure.FullTarget)]
    public void RejectionHasNoSideEffects(int amount, string from, string to, HeatFailure failure)
    {
        ThermalEntity[] initial = [
            new("a", "water", "bank", 1, 4, ThermalTags.Freezable),
            new("b", "heart", "bank", 0, 4),
            new("full", "drill", "bank", 6, 6)
        ];
        var world = new HeatSimulation(initial);
        var result = world.Execute(new("player", from, to, amount));
        Assert.Equal(failure, result.Failure);
        Assert.Equal(0, result.Transferred);
        Assert.Empty(result.Changes);
        Assert.All(initial, entity => Assert.Equal(entity, world.Get(entity.InstanceId)));
    }

    [Theory]
    [InlineData(1, 0, 2, 1)]
    [InlineData(4, 3, 2, 1)]
    [InlineData(4, 0, 1, 1)]
    [InlineData(4, 0, int.MaxValue, 4)]
    public void TransferIsBoundedByBothEndsAndRequest(int source, int target, int requested, int actual)
    {
        var world = new HeatSimulation([
            new("a", "container", "bank", source, 4),
            new("b", "container", "bank", target, 4)
        ]);
        var result = world.Execute(new("machine", "a", "b", requested));
        Assert.Equal(actual, result.Transferred);
        Assert.Equal(source - actual, world.Get("a").Heat);
        Assert.Equal(target + actual, world.Get("b").Heat);
        Assert.Equal([HeatRule.Withdraw, HeatRule.Deposit], Rules(result));
    }

    [Fact]
    public void AllSmallTransfersConserveHeatAndReplayExactly()
    {
        for (int a = 0; a <= 4; a++)
        for (int b = 0; b <= 6; b++)
        for (int request = 0; request <= 7; request++)
        {
            ThermalEntity[] initial = [
                new("water", "ditch", "left", a, 4, ThermalTags.Freezable),
                new("food", "corpse", "right", b, 6, Corpse)
            ];
            var command = new HeatTransfer("machine", "water", "food", request);
            var world = new HeatSimulation(initial);
            var result = world.Execute(command);
            var replay = new HeatSimulation(initial).Execute(command);
            Assert.Equal(result.Changes, replay.Changes);
            int remaining = world.Get("water").Heat;
            int received = world.Get("food").Heat;
            Assert.InRange(remaining, 0, a);
            Assert.InRange(received, b, 6);
            Assert.Equal(a + b, remaining + received);
            Assert.Equal(a - remaining, result.Transferred);
            Assert.InRange(result.Transferred, 0, request);
            Assert.True(remaining == 0 || received == 6 || result.Transferred == request);
            Assert.Equal(remaining == 0, world.Get("water").IsIceBridge);
            Assert.Equal(received < 2, world.Get("food").HasActiveOrgan);
            Assert.Equal(received < 4, world.Get("food").IsEdible);
        }
    }

    [Fact]
    public void BothEndpointsReactInOrderAndIceThawsAtOne()
    {
        var world = new HeatSimulation([
            new("a", "water", "left", 1, 4, ThermalTags.Freezable),
            new("b", "water", "right", 0, 4, ThermalTags.Freezable)
        ]);
        var result = world.Execute(new("machine", "a", "b", 1));
        Assert.Equal([HeatRule.Withdraw, HeatRule.Deposit, HeatRule.Freeze, HeatRule.Thaw], Rules(result));
        Assert.True(world.Get("a").IsIceBridge);
        Assert.False(world.Get("b").IsIceBridge);
    }

    [Fact]
    public void DirectCharringSkipsCookingAndCoolingDoesNotRestoreFoodOrOrgan()
    {
        var world = new HeatSimulation([
            new("drill", "heater", "bank", 4, 6),
            new("body", "beetle", "bank", 0, 6, Corpse)
        ]);
        var result = world.Execute(new("machine", "drill", "body", 4));
        Assert.Equal([HeatRule.Withdraw, HeatRule.Deposit, HeatRule.Char, HeatRule.DeactivateOrgan], Rules(result));
        Assert.Equal([HeatRule.Withdraw, HeatRule.Deposit], Rules(world.Execute(new("machine", "body", "drill", 4))));
        Assert.Equal(CookingStage.Charred, world.Get("body").Cooking);
        Assert.False(world.Get("body").IsEdible);
        Assert.False(world.Get("body").HasActiveOrgan);
    }

    [Fact]
    public void ReheatingDoesNotRepeatCookingAndRemovedOrganIsUnaffected()
    {
        var world = new HeatSimulation([
            new("heart", "entropy_heart", "bank", 4, 4),
            new("body", "beetle", "bank", 0, 6, ThermalTags.Cookable)
        ]);
        var release = HeatTransfer.Release("player", "heart", "body");
        Assert.Equal([HeatRule.Withdraw, HeatRule.Deposit, HeatRule.Cook], Rules(world.Execute(release)));
        Assert.Equal(2, world.Get("heart").Heat);
        world.Execute(HeatTransfer.Absorb("player", "body", "heart"));
        Assert.Equal(CookingStage.Cooked, world.Get("body").Cooking);
        Assert.Equal([HeatRule.Withdraw, HeatRule.Deposit], Rules(world.Execute(release)));
        Assert.Equal([HeatRule.Withdraw, HeatRule.Deposit, HeatRule.Char], Rules(world.Execute(release)));
    }

    [Theory]
    [InlineData(-1, 4)]
    [InlineData(0, 0)]
    [InlineData(5, 4)]
    public void InvalidContainerIsRejected(int heat, int capacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new HeatSimulation([new("a", "container", "bank", heat, capacity)]));
    }

    private static HeatRule[] Rules(HeatResult result) => result.Changes.Select(change => change.Rule).ToArray();
}
