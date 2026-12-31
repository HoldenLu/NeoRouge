namespace Neo.Core;

public sealed class HeatSimulation
{
    private const int CookingThreshold = 2;
    private const int CharringThreshold = 4;
    private const int OrganThreshold = 2;
    private readonly Dictionary<string, ThermalEntity> entities = new(StringComparer.Ordinal);

    public HeatSimulation(IEnumerable<ThermalEntity> initial)
    {
        foreach (var entity in initial)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(entity.InstanceId);
            ArgumentException.ThrowIfNullOrWhiteSpace(entity.DefinitionId);
            ArgumentException.ThrowIfNullOrWhiteSpace(entity.PositionId);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(entity.Capacity);
            ArgumentOutOfRangeException.ThrowIfNegative(entity.Heat);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(entity.Heat, entity.Capacity);
            entities.Add(entity.InstanceId, ApplyHeat(entity, entity.Heat));
        }
    }

    public ThermalEntity Get(string instanceId) => entities[instanceId];

    public HeatResult Execute(HeatTransfer command, long tick = 0)
    {
        HeatResult Reject(HeatFailure failure) => new(command, 0, failure, []);

        if (string.IsNullOrWhiteSpace(command.ActorId))
            return Reject(HeatFailure.InvalidActor);
        if (command.Amount < 0)
            return Reject(HeatFailure.NegativeAmount);
        if (command.Amount == 0)
            return Reject(HeatFailure.ZeroAmount);
        if (command.FromId == command.ToId)
            return Reject(HeatFailure.SameEntity);
        if (string.IsNullOrWhiteSpace(command.FromId) || !entities.TryGetValue(command.FromId, out var source))
            return Reject(HeatFailure.UnknownSource);
        if (string.IsNullOrWhiteSpace(command.ToId) || !entities.TryGetValue(command.ToId, out var target))
            return Reject(HeatFailure.UnknownTarget);
        if (source.Heat == 0)
            return Reject(HeatFailure.EmptySource);
        if (target.Heat == target.Capacity)
            return Reject(HeatFailure.FullTarget);

        int amount = Math.Min(command.Amount, Math.Min(source.Heat, target.Capacity - target.Heat));
        var from = ApplyHeat(source, source.Heat - amount);
        var to = ApplyHeat(target, target.Heat + amount);
        var changes = new List<HeatChange>
        {
            new(tick, source.InstanceId, source.InstanceId, HeatRule.Withdraw,
                source.Heat, from.Heat, "热量转出"),
            new(tick, source.InstanceId, target.InstanceId, HeatRule.Deposit,
                target.Heat, to.Heat, "热量转入")
        };

        // 固定先记两端收支，再依次记录来源与接收方的反应。全部算完后才写回。
        RecordReactions(source, from);
        RecordReactions(target, to);
        entities[from.InstanceId] = from;
        entities[to.InstanceId] = to;
        return new(command, amount, HeatFailure.None, changes.AsReadOnly());

        void RecordReactions(ThermalEntity before, ThermalEntity after)
        {
            void Record(HeatRule rule, int oldValue, int newValue, string reason) =>
                changes.Add(new(tick, source.InstanceId, after.InstanceId, rule, oldValue, newValue, reason));

            if (before.IsIceBridge != after.IsIceBridge)
            {
                if (after.IsIceBridge)
                    Record(HeatRule.Freeze, 0, 1, "热量归零，形成冰路");
                else
                    Record(HeatRule.Thaw, 1, 0, "热量回升，冰路消失");
            }
            if (before.Cooking != after.Cooking)
            {
                bool charred = after.Cooking == CookingStage.Charred;
                Record(charred ? HeatRule.Char : HeatRule.Cook, (int)before.Cooking, (int)after.Cooking,
                    charred ? "达到焦化阈值，不可食用" : "达到熟化阈值");
            }
            if (before.HasActiveOrgan && !after.HasActiveOrgan)
                Record(HeatRule.DeactivateOrgan, 1, 0, "器官受热失活");
        }
    }

    private static ThermalEntity ApplyHeat(ThermalEntity entity, int heat)
    {
        // 熟化、焦化与失活不可逆。一次跨过两个阈值时只保留焦化结果。
        var stage = entity.Cooking;
        if (entity.Tags.HasFlag(ThermalTags.Cookable))
        {
            if (heat >= CharringThreshold)
                stage = CookingStage.Charred;
            else if (heat >= CookingThreshold && stage == CookingStage.Raw)
                stage = CookingStage.Cooked;
        }
        return entity with
        {
            Heat = heat,
            Cooking = stage,
            OrganInactive = entity.OrganInactive || (entity.HasActiveOrgan && heat >= OrganThreshold)
        };
    }
}
