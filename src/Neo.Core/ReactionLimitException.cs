namespace Neo.Core;

// 诊断数据独立于回滚后的世界。仅凭这些输入即可重放出错的热量链。
public sealed class ReactionLimitException : InvalidOperationException
{
    internal ReactionLimitException(long tick, HeatTransfer root, ThermalEntity[] initial,
        HeatReaction[] reactions, List<HeatChange> trace)
        : base($"tick {tick}，{root.ActorId} 的热量连锁超过 {HeatSimulation.ReactionLimit} 次，已回滚。")
    {
        Tick = tick;
        Root = root;
        Initial = Array.AsReadOnly(initial);
        Reactions = Array.AsReadOnly(reactions);
        Trace = trace.AsReadOnly();
    }

    public long Tick { get; }
    public HeatTransfer Root { get; }
    public IReadOnlyList<ThermalEntity> Initial { get; }
    public IReadOnlyList<HeatReaction> Reactions { get; }
    public IReadOnlyList<HeatChange> Trace { get; }
    public uint? RunSeed { get; internal set; }
    public PlayerAction? Step { get; internal set; }
}
