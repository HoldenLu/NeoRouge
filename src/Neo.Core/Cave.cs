namespace Neo.Core;

// M1 单房验收数据。模拟规则不依赖这里的物种名或实例 ID。
public static class Cave
{
    public static RunSimulation Create(uint seed) => new([
        new("heart", "entropy_heart", "entrance", 0, 4),
        new("drill", "drill", "entrance", 4, 6, ThermalTags.HeatGenerator),
        new("body", "beetle", "entrance", 0, 6, ThermalTags.Cookable | ThermalTags.HeatSensitiveOrgan),
        new("ditch", "water", "channel", 2, 4, ThermalTags.Freezable),
        new("controller", "spinal_controller", "bypass", 0, 4)
    ], seed, room: new RoomDefinition("exit", [
        ("entrance", "channel"), ("channel", "exit"),
        ("entrance", "bypass"), ("bypass", "exit")
    ], [new("ditch", "entrance")], new("predator", "exit", ActionTicks: 20), new("soldier", "controller")));
}
