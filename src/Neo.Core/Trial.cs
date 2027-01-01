namespace Neo.Core;

public enum Relic { Ring, Cannon, Armor }
public enum PlayMode { Combat, Exploration }
public enum Art { Hit, Gather, Channel, Pierce, Strip, Bash, Shot, Reload, Ignite, Counter, Reflect, Release }
public enum Shape { None, Sword, Spear, Shield, Axe, Hammer }

public sealed record Technique(string Name, int EnergyCost, int TimeCost, int Power = 0, int Block = 0,
    Art Art = Art.Hit, Shape Shape = Shape.None, int Barrel = 0, bool Retain = false)
{
    public bool Targeted => Power > 0 || Art is Art.Bash or Art.Release;
    public string Effect => Art switch
    {
        Art.Gather => "聚合 +2 碎片",
        Art.Channel => "耗至多4片 · 每片+2伤",
        Art.Pierce => "穿盾 · 对盾获1片",
        Art.Strip => "先削4盾",
        Art.Bash => "格挡转伤 · 上限20",
        Art.Shot => Barrel < 0 ? "左弹 −1 · 附岩1" : "右弹 −1 · 附岩1",
        Art.Reload => "两仓装满",
        Art.Ignite => "引爆每层 +5伤",
        Art.Counter => "本轮受击反击5",
        Art.Reflect => "本轮反弹半数攻击",
        Art.Release => "清空暗能 · 每点+2伤",
        _ => Retain ? "保留" : ""
    };
}

public sealed record Intent(string Name, int Damage, int Guard = 0, int BreakAt = 0, int Hits = 1);
public sealed record Foe(string Name, int Life, int Interval, IReadOnlyList<Intent> Pattern, int Sprite = 0);
public sealed record Opponent(string Id, Foe Type, long Due, int Hp, int Phase = 0, int Guard = 0,
    int Lava = 0, int Strain = 0)
{
    public Intent Intent => Type.Pattern[Phase % Type.Pattern.Count];
}
public sealed record BattleView(Relic Relic, PlayMode Mode, int Stage, int DeckSize, int Hp, int Energy,
    int Block, int Shards, Shape Form, int Left, int Right, int Dark, int Counter, bool Reflect,
    IReadOnlyList<Opponent> Enemies, long Tick, IReadOnlyList<Technique> Rewards);

public static class Trial
{
    public const int Energy = 3, Draw = 5, Recovery = 2, Magazine = 3, Life = 60, Stages = 4;
    public static string Title(Relic relic) => relic switch
    {
        Relic.Ring => "地核岩环",
        Relic.Cannon => "熔核双筒炮甲",
        _ => "暗核铠甲"
    };

    // 岩环沿用旧牌表的形态和数值，耗时为新参数。另两套为临时牌库。
    public static Technique[] Starter(Relic relic)
    {
        Technique sword = new("晶剑斩", 1, 1, 4, Art: Art.Channel, Shape: Shape.Sword);
        Technique shield = new("岩晶盾", 1, 1, Block: 5, Shape: Shape.Shield);
        Technique left = new("左膛速射", 1, 0, 4, Art: Art.Shot, Barrel: -1);
        Technique right = new("右膛速射", 1, 0, 4, Art: Art.Shot, Barrel: 1);
        Technique load = new("双筒装填", 1, 2, Block: 3, Art: Art.Reload);
        Technique ignite = new("熔岩激流", 1, 2, 3, Art: Art.Ignite);
        Technique hit = new("暗刃", 1, 1, 6);
        Technique guard = new("迎击", 1, 1, Block: 5, Art: Art.Counter);
        Technique burst = new("夜蚀", 1, 2, 4, Art: Art.Release);
        return relic switch
        {
            Relic.Ring => [sword, sword, shield, shield, new("岩环蓄力", 1, 1, 0, 2, Art.Gather, Shape.Shield),
                new("晶矛刺", 1, 1, 4, Art: Art.Pierce, Shape: Shape.Spear),
                new("裂甲飞斧", 1, 2, 5, Art: Art.Strip, Shape: Shape.Axe),
                new("地核重锤", 2, 3, 12, Shape: Shape.Hammer),
                new("矛尖探刺", 0, 1, 3, Art: Art.Pierce, Shape: Shape.Spear),
                new("岩屑护身", 0, 1, Block: 3, Shape: Shape.Shield)],
            Relic.Cannon => [left, right, left, right, left, right, load, load, ignite, ignite,
                new("炮架支撑", 1, 1, Block: 7, Retain: true)],
            _ => [hit, hit, hit, guard, guard, new("荆棘甲", 1, 1, Block: 4, Art: Art.Reflect),
                burst, burst, new("深渊劈斩", 2, 3, 13), new("影步", 0, 1, Block: 3)]
        };
    }

    public static Technique[] Pool(Relic relic) => relic switch
    {
        Relic.Ring => [new("岩盾撞", 0, 1, Art: Art.Bash, Shape: Shape.Shield),
            new("穿心晶矛", 1, 1, 7, Art: Art.Pierce, Shape: Shape.Spear),
            new("地核铁壁", 1, 1, Block: 9, Shape: Shape.Shield),
            new("晶剑裂隙", 1, 1, 6, Art: Art.Channel, Shape: Shape.Sword)],
        Relic.Cannon => [new("左膛穿焰", 1, 0, 8, Art: Art.Shot, Barrel: -1),
            new("右膛穿焰", 1, 0, 8, Art: Art.Shot, Barrel: 1),
            new("弹链回填", 0, 2, Block: 5, Art: Art.Reload),
            new("地火收割", 1, 1, 7, Art: Art.Ignite)],
        _ => [new("黑潮", 1, 1, 8, Art: Art.Release), new("反震", 0, 1, Block: 4, Art: Art.Counter),
            new("镜甲", 1, 1, Block: 9, Art: Art.Reflect), new("暗袭", 1, 0, 7)]
    };

    public static Foe[] Wave(int stage) => stage switch
    {
        1 => [new("岩缝虫", 15, 5, [new("咬合", 5), new("蜷身", 2, 4)]),
            new("晶翼蝠", 14, 4, [new("掠袭", 4), new("俯冲", 7)], 1)],
        2 => [new("岩甲蜥", 23, 6, [new("缩甲", 3, 7), new("尾扫", 8)], 2),
            new("赤脊火蜥", 19, 5, [new("连爪", 3, Hits: 2)], 3)],
        3 => [new("精英 · 熔核巨蝎", 52, 7, [new("钳击", 9, 6), new("尾针", 5, Hits: 3)], 4)],
        _ => [new("守刻者", 84, 8, [new("蓄势重击", 24, BreakAt: 17), new("横挡", 8, 5),
            new("双刺", 6, Hits: 2)], 5)]
    };
}

public sealed partial class RunSimulation
{
    public static RunSimulation StartTrial(Relic relic, uint seed, Foe[]? enemies = null,
        Technique[]? cards = null, int hp = Trial.Life, ScheduledEffect? threat = null)
    {
        if (threat != null && threat.Effect is not WorldEffect.NewThreat)
            throw new ArgumentException("战斗插入仅接受威胁通知", nameof(threat));
        var run = new RunSimulation([], seed, hitPoints: hp, timeline: threat == null ? [] : [threat]);
        run.state.StartBattle(relic, seed, enemies ?? Trial.Wave(1), cards ?? Trial.Starter(relic));
        return run;
    }

    // 战后只开放观察能力。直接读取已有实体，不触发时间或额外随机。
    public IReadOnlyList<PlayerAction> ExplorationHand => state.Battle?.Mode == PlayMode.Exploration
        ? [new PlayerAction.Observe()] : [];

    public bool ContinueTrial(int reward = -1) => state.ContinueTrial(reward);
}
