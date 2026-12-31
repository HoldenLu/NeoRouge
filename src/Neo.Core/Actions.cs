namespace Neo.Core;

public abstract record PlayerAction
{
    private PlayerAction() { }

    public sealed record Observe : PlayerAction;
    public sealed record Wait : PlayerAction;
    public sealed record EndTurn : PlayerAction;
    public sealed record Transfer(string FromId, string ToId, string? CardId = null) : PlayerAction;
}

// 原型只需牌实例和耗时。具体牌种与目标范围留给内容层接入。
public sealed record ActionCard(string InstanceId, int DurationTicks = 10);

// 房间初始化时已排定的外部行动。时间是绝对完成时刻。
public sealed record ScheduledEffect(long Tick, WorldEffect Effect, bool IsPublic = true);

public abstract record WorldEffect
{
    private WorldEffect() { }

    public sealed record DamagePlayer(string SourceId, int Amount) : WorldEffect;
    public sealed record RemoveTarget(string SourceId, string TargetId) : WorldEffect;
    public sealed record Transfer(HeatTransfer Command) : WorldEffect;
    public sealed record NewThreat(string SourceId) : WorldEffect;
}

public enum StopReason
{
    Completed, InvalidPlan, InvalidTarget, CardUnavailable, Interrupted,
    NewThreat, PlayerDied, TurnEnded
}

public enum EventKind
{
    Started, Completed, Interrupted, HeatResolved, TargetRemoved, Damage, Threat,
    CardPending, CardDiscarded, CardReturned, HandDiscarded, Recovered, Drew
}

public sealed record RunEvent(long Tick, EventKind Kind, string SourceId, string TargetId,
    int Before, int After, string? CardId = null, HeatResult? Heat = null);

// 预览与正式执行共用结果格式。只给出抽牌数，不暴露未来的牌序或随机状态。
public sealed record PlanResult(StopReason Stop, int CompletedSteps, long Tick, int ActionPoints,
    int HitPoints, int HandCount, IReadOnlyList<RunEvent> Events, HeatFailure Failure, bool Uncertain);

public sealed record RunSnapshot(long Tick, int ActionPoints, int HitPoints,
    IReadOnlyList<ThermalEntity> Entities, IReadOnlyList<ActionCard> Hand,
    int DrawCount, int DiscardCount, ActionCard? PendingCard, IReadOnlyList<ScheduledEffect> PublicTimeline);
