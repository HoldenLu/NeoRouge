namespace Neo.Core;

public enum HeatFlow { Transfer, Generation, Cooling }

// 基础作用允许一次跨多个阈值，普通吸放的上限属于行动规则。
public sealed record HeatTransfer(string ActorId, string FromId, string ToId, int Amount)
{
    public const int StandardAmount = 2;
    public HeatFlow Flow { get; internal init; }

    internal static HeatTransfer Generate(string id) =>
        new(id, "environment", id, 1) { Flow = HeatFlow.Generation };

    internal static HeatTransfer Cool(string id) =>
        new(id, id, "environment", int.MaxValue) { Flow = HeatFlow.Cooling };

    public static HeatTransfer Absorb(string actorId, string sourceId, string heartId) =>
        new(actorId, sourceId, heartId, StandardAmount);

    public static HeatTransfer Release(string actorId, string heartId, string targetId) =>
        new(actorId, heartId, targetId, StandardAmount);
}

public enum HeatFailure
{
    None, InvalidActor, NegativeAmount, ZeroAmount, SameEntity,
    UnknownSource, UnknownTarget, EmptySource, FullTarget
}

public enum HeatRule { Withdraw, Deposit, Freeze, Thaw, Cook, Char, DeactivateOrgan }

public sealed record HeatChange(
    long Tick, string SourceId, string TargetId, HeatRule Rule,
    int Before, int After, string Reason)
{
    public required string ActorId { get; init; }
    // 指向同一结果内触发本次转移的变化，根作用没有上游变化。
    public int? TriggerIndex { get; init; }
}

public sealed record HeatReaction(string TargetId, HeatRule Trigger, HeatTransfer Effect);

public sealed record HeatResult(
    HeatTransfer Command, int Transferred, HeatFailure Failure, IReadOnlyList<HeatChange> Changes);
