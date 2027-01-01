namespace Neo.Core;

public sealed class HeatSimulation
{
    private const int CookingThreshold = 2;
    private const int CharringThreshold = 4;
    private const int OrganThreshold = 2;
    public const int ReactionLimit = 64;
    private Dictionary<string, ThermalEntity> entities = new(StringComparer.Ordinal);
    private readonly HeatReaction[] reactions;

    public HeatSimulation(IEnumerable<ThermalEntity> initial, IEnumerable<HeatReaction>? reactions = null)
    {
        this.reactions = reactions?.ToArray() ?? [];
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

    internal ThermalEntity[] Snapshot() => entities.Values.OrderBy(e => e.InstanceId, StringComparer.Ordinal).ToArray();
    internal void Add(ThermalEntity entity) => entities.Add(entity.InstanceId, ApplyHeat(entity, entity.Heat));
    internal bool Remove(string id) => entities.Remove(id);
    internal ThermalEntity? Find(string id) => string.IsNullOrWhiteSpace(id) ? null : entities.GetValueOrDefault(id);
    internal void Move(string id, string position) => entities[id] = Get(id) with { PositionId = position };
    internal void ExtractOrgan(string id) =>
        entities[id] = Get(id) with { Tags = Get(id).Tags & ~ThermalTags.HeatSensitiveOrgan };

    internal HeatSimulation Copy()
    {
        // 实体与反应定义均为不可变值，只有实例索引需要单独持有。
        var copy = (HeatSimulation)MemberwiseClone();
        copy.entities = new(entities, StringComparer.Ordinal);
        return copy;
    }

    internal HeatFailure Validate(HeatTransfer command)
    {
        if (string.IsNullOrWhiteSpace(command.ActorId))
            return HeatFailure.InvalidActor;
        if (command.Amount < 0)
            return HeatFailure.NegativeAmount;
        if (command.Amount == 0)
            return HeatFailure.ZeroAmount;
        if (command.Flow == HeatFlow.Transfer && command.FromId == command.ToId)
            return HeatFailure.SameEntity;
        var source = command.Flow == HeatFlow.Generation ? null : Find(command.FromId);
        var target = command.Flow == HeatFlow.Cooling ? null : Find(command.ToId);
        if (source == null && command.Flow != HeatFlow.Generation)
            return HeatFailure.UnknownSource;
        if (target == null && command.Flow != HeatFlow.Cooling)
            return HeatFailure.UnknownTarget;
        if (source?.Heat == 0)
            return HeatFailure.EmptySource;
        if (target != null && target.Heat == target.Capacity)
            return HeatFailure.FullTarget;
        return HeatFailure.None;
    }

    public HeatResult Execute(HeatTransfer command, long tick = 0)
    {
        var failure = Validate(command);
        if (failure != HeatFailure.None)
            return new(command, 0, failure, []);

        var changes = new List<HeatChange>();
        var working = reactions.Length == 0 ? this : Copy();
        int transferred = working.Apply(command, tick, null, changes);
        int count = 0;

        // 变化记录兼作先进先出队列。按变化顺序、再按定义顺序派生，禁止递归。
        for (int i = 0; i < changes.Count; i++)
        {
            var change = changes[i];
            if (change.Rule is not (HeatRule.Withdraw or HeatRule.Deposit))
                CountReaction();

            foreach (var reaction in reactions)
            {
                if (reaction.Trigger != change.Rule || reaction.TargetId != change.TargetId)
                    continue;
                if (working.Validate(reaction.Effect) != HeatFailure.None)
                    continue;

                CountReaction();
                working.Apply(reaction.Effect, tick, i, changes);
            }
        }
        entities = working.entities;
        return new(command, transferred, HeatFailure.None, changes.AsReadOnly());

        void CountReaction()
        {
            if (++count > ReactionLimit)
                throw new ReactionLimitException(tick, command, Snapshot(), reactions, changes);
        }
    }

    private int Apply(HeatTransfer command, long tick, int? trigger, List<HeatChange> changes)
    {
        // 外部产热、散热只有一端属于房间，仍走相同的阈值与连锁处理。
        var source = command.Flow == HeatFlow.Generation ? null : entities[command.FromId];
        var target = command.Flow == HeatFlow.Cooling ? null : entities[command.ToId];
        int amount = Math.Min(command.Amount, source?.Heat ?? int.MaxValue);
        if (target != null)
            amount = Math.Min(amount, target.Capacity - target.Heat);
        var from = source == null ? null : ApplyHeat(source, source.Heat - amount);
        var to = target == null ? null : ApplyHeat(target, target.Heat + amount);
        void Record(string id, HeatRule rule, int oldValue, int newValue, string reason) =>
            changes.Add(new(tick, command.FromId, id, rule, oldValue, newValue, reason)
            {
                ActorId = command.ActorId,
                TriggerIndex = trigger
            });

        if (source != null)
            Record(source.InstanceId, HeatRule.Withdraw, source.Heat, from!.Heat, target == null ? "散热至环境" : "热量转出");
        if (target != null)
            Record(target.InstanceId, HeatRule.Deposit, target.Heat, to!.Heat, source == null ? "外部产热" : "热量转入");

        // 固定先记两端收支，再依次记录来源与接收方的反应。全部算完后才写回。
        if (from != null)
        {
            RecordReactions(source!, from);
            entities[from.InstanceId] = from;
        }
        if (to != null)
        {
            RecordReactions(target!, to);
            entities[to.InstanceId] = to;
        }
        return amount;

        void RecordReactions(ThermalEntity before, ThermalEntity after)
        {
            if (before.IsIceBridge != after.IsIceBridge)
            {
                if (after.IsIceBridge)
                    Record(after.InstanceId, HeatRule.Freeze, 0, 1, "热量归零，形成冰路");
                else
                    Record(after.InstanceId, HeatRule.Thaw, 1, 0, "热量回升，冰路消失");
            }
            if (before.Cooking != after.Cooking)
            {
                bool charred = after.Cooking == CookingStage.Charred;
                Record(after.InstanceId, charred ? HeatRule.Char : HeatRule.Cook, (int)before.Cooking, (int)after.Cooking,
                    charred ? "达到焦化阈值，不可食用" : "达到熟化阈值");
            }
            if (before.HasActiveOrgan && !after.HasActiveOrgan)
                Record(after.InstanceId, HeatRule.DeactivateOrgan, 1, 0, "器官受热失活");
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
