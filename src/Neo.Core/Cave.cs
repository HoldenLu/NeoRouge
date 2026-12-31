namespace Neo.Core;

// M1 单房验收数据。模拟规则不依赖这里的物种名或实例 ID。
public static class Cave
{
    public static IReadOnlyList<ActionCard> StartingDeck { get; } = Array.AsReadOnly<ActionCard>([
        new("bridge-1"), new("chill-1", 5, CardEffect.Absorb), new("lure-1", 10, CardEffect.Throw, 2),
        new("bridge-2"), new("chill-2", 5, CardEffect.Absorb), new("lure-2", 10, CardEffect.Throw, 2)
    ]);

    public static RunSimulation Create(uint seed) => new([
        new("heart", "entropy_heart", "entrance", 0, 4),
        new("drill", "drill", "entrance", 4, 6, ThermalTags.HeatGenerator),
        new("body", "beetle", "entrance", 0, 6,
            ThermalTags.Corpse | ThermalTags.Cookable | ThermalTags.HeatSensitiveOrgan),
        new("ditch", "water", "channel", 2, 4, ThermalTags.Freezable),
        new("controller", "spinal_controller", "bypass", 0, 4)
    ], seed, deck: StartingDeck, room: new RoomDefinition("exit", [
        ("entrance", "alcove"),
        ("entrance", "channel"), ("channel", "exit"),
        ("entrance", "bypass"), ("bypass", "exit")
    ], [new("ditch", "entrance")], new("predator", "exit", ActionTicks: 20), new("soldier", "controller")));
}
