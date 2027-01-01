namespace Neo.Core;

public abstract record PlayerAction
{
    private PlayerAction() { }

    public sealed record Play(string CardId, string TargetId = "") : PlayerAction;
    public sealed record Observe : PlayerAction;
    public sealed record Wait : PlayerAction;
    public sealed record EndTurn : PlayerAction;
    public sealed record Transfer(string FromId, string ToId, string? CardId = null) : PlayerAction;
    public sealed record Throw(string TargetId, string Destination, string CardId) : PlayerAction;
    public sealed record Move(string Destination) : PlayerAction;
    public sealed record Eat(string TargetId) : PlayerAction;
    public sealed record Harvest(string TargetId) : PlayerAction;
    public sealed record Implant : PlayerAction;
    public sealed record Detach(string ControllerId) : PlayerAction;
    public sealed record Leave : PlayerAction;
}

// 卡牌限定可用的基础操作、耗时和距离。实例 ID 只用于追踪牌区。
public enum CardEffect { Transfer, Absorb, Throw }
public sealed record ActionCard(string InstanceId, int DurationTicks = 10,
    CardEffect Effect = CardEffect.Transfer, int Range = 1, Technique? Skill = null)
{
    public int EnergyCost => Skill?.EnergyCost ?? 1;
    public int TimeCost => DurationTicks;
}

// 初始行动和模拟过程中新增的行动共用绝对完成时刻。
public sealed record ScheduledEffect(long Tick, WorldEffect Effect, bool IsPublic = true);

public abstract record WorldEffect
{
    public sealed record EnemyTurn(string Id) : WorldEffect;
    private WorldEffect() { }

    public sealed record DamagePlayer(string SourceId, int Amount, bool IsHeat = false) : WorldEffect;
    public sealed record RemoveTarget(string SourceId, string TargetId) : WorldEffect;
    public sealed record Transfer(HeatTransfer Command) : WorldEffect;
    public sealed record NewThreat(string SourceId) : WorldEffect;
    public sealed record Generate(string SourceId) : WorldEffect;
    public sealed record PredatorTurn(string ActorId, PredatorAction Action, string? TargetId = null,
        string? Destination = null) : WorldEffect;
    public sealed record ForcedAttack(string SoldierId, int ShutdownNumber) : WorldEffect;
    public sealed record CoolController(string ControllerId, int ShutdownNumber) : WorldEffect;
}

public enum StopReason
{
    Completed, InvalidPlan, InvalidTarget, CardUnavailable, Interrupted,
    NewThreat, PlayerDied, TurnEnded, RoomCompleted
}

public enum EventKind
{
    Pulse, Strike, Guard, Broken, Slain, Riposte,
    Started, Completed, Interrupted, HeatResolved, TargetRemoved, Damage, Threat,
    CardPending, CardDiscarded, CardReturned, HandDiscarded, Recovered, Drew,
    Moved, Retreated, Thrown, Ate, Harvested, Implanted, Shutdown, Restarted, Released,
    AttackCancelled, Missed, Sated, Awoke, Left, Intent
}

public sealed record RunEvent(long Tick, EventKind Kind, string SourceId, string TargetId,
    int Before, int After, string? CardId = null, HeatResult? Heat = null,
    string? FromPosition = null, ScheduledEffect? Intent = null, string? ToPosition = null, BattleView? Frame = null, string? Detail = null);

// 预览与正式执行共用结果格式。只给出抽牌数，不暴露未来的牌序或随机状态。
public sealed record PlanResult(StopReason Stop, int CompletedSteps, long Tick, int ActionPoints,
    int HitPoints, int HandCount, IReadOnlyList<RunEvent> Events, HeatFailure Failure, bool Uncertain,
    RoomSnapshot? Room = null, IReadOnlyList<ThermalEntity>? Entities = null, BattleView? Battle = null);

public sealed record RunSnapshot(long Tick, int ActionPoints, int HitPoints,
    IReadOnlyList<ThermalEntity> Entities, IReadOnlyList<ActionCard> Hand,
    int DrawCount, int DiscardCount, ActionCard? PendingCard, IReadOnlyList<ScheduledEffect> PublicTimeline,
    RoomSnapshot? Room = null, BattleView? Battle = null);
