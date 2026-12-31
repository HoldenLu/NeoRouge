namespace Neo.Core;

// 基础作用允许一次跨多个阈值，普通吸放的上限属于行动规则。
public sealed record HeatTransfer(string ActorId, string FromId, string ToId, int Amount)
{
    public static HeatTransfer Absorb(string actorId, string sourceId, string heartId) =>
        new(actorId, sourceId, heartId, 2);

    public static HeatTransfer Release(string actorId, string heartId, string targetId) =>
        new(actorId, heartId, targetId, 2);
}

public enum HeatFailure
{
    None, InvalidActor, NegativeAmount, ZeroAmount, SameEntity,
    UnknownSource, UnknownTarget, EmptySource, FullTarget
}

public enum HeatRule { Withdraw, Deposit, Freeze, Thaw, Cook, Char, DeactivateOrgan }

public sealed record HeatChange(
    long Tick, string SourceId, string TargetId, HeatRule Rule,
    int Before, int After, string Reason);

public sealed record HeatResult(
    HeatTransfer Command, int Transferred, HeatFailure Failure, IReadOnlyList<HeatChange> Changes);
