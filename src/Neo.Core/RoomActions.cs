namespace Neo.Core;

internal sealed partial class RunState
{
    private readonly RoomMap? map;
    private readonly int maxHitPoints;
    private string lastBank = "";
    private OrganState? organ;
    private PredatorState? predator;
    private SoldierState? soldier;
    public bool RoomComplete { get; private set; }

    private string Position { get; set; } = "";

    public RoomSnapshot? RoomView() => map == null ? null :
        new(Position, lastBank, map.Exit, RoomComplete, maxHitPoints, organ, predator, soldier);

    private void InitializeRoom()
    {
        if (heat.Find(heartId) is not { } heart || !map!.Passable(heart.PositionId, heat))
            throw new ArgumentException("起点必须可通行且包含玩家心脏。");
        Position = heart.PositionId;
        lastBank = map.Crossing(Position)?.SafeBank ?? Position;

        var initial = heat.Snapshot();
        foreach (var entity in initial)
            if (entity.Tags.HasFlag(ThermalTags.HeatGenerator))
                Schedule(map.GeneratorTicks, new WorldEffect.Generate(entity.InstanceId));

        var ids = initial.Select(e => e.InstanceId).ToHashSet(StringComparer.Ordinal);
        if (!ids.Add(Player))
            throw new ArgumentException("房间实体与玩家 ID 重复。");
        if (map.Predator is { } animal)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(animal.Id);
            if (!ids.Add(animal.Id) || !map.Passable(animal.Position, heat) || animal.ActionTicks <= 0 ||
                animal.Damage <= 0 || animal.Sight < 0 || animal.HitPoints <= 0 || animal.HitPoints > animal.MaxHitPoints)
                throw new ArgumentException("捕食者的身份、起点或属性无效。");
            predator = new(animal.Id, animal.Position, map.Crossing(animal.Position)?.SafeBank ?? animal.Position,
                animal.HitPoints, 0);
            DecidePredator(null);
        }
        if (map.Soldier is { } guard)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(guard.Id);
            if (!ids.Add(guard.Id) || guard.ControllerId == heartId || guard.AttackTicks <= 0 || guard.Damage <= 0 ||
                heat.Find(guard.ControllerId) is not { Capacity: >= 2 } controller)
                throw new ArgumentException("士兵必须有独立的控制器和有效的攻击参数。");
            soldier = new(guard.Id, controller.PositionId, controller.InstanceId);
            if (controller.Heat >= 2)
                Shutdown(null);
            else
                ArmSoldier(null);
        }
    }

    private bool CanPerform(PlayerAction step)
    {
        if (step is PlayerAction.Wait)
            return true;
        if (map == null)
            return step is PlayerAction.Transfer;

        // 缺失的热量目标交由统一校验返回具体失败原因，避免退化成单纯的距离错误。
        bool InReach(string id, bool allowMissing = false) =>
            heat.Find(id) is { } entity ? map.InRange(Position, entity.PositionId, pending?.Range ?? 1) : allowMissing;
        return step switch
        {
            PlayerAction.Move move => map.Adjacent(Position, move.Destination) && map.Passable(move.Destination, heat),
            PlayerAction.Throw toss => CanThrow(toss),
            PlayerAction.Transfer action => InReach(action.FromId, allowMissing: true) && InReach(action.ToId, allowMissing: true),
            PlayerAction.Eat eat => CanEat(Position, eat.TargetId),
            PlayerAction.Harvest cut => organ == null && InReach(cut.TargetId) && heat.Get(cut.TargetId).HasActiveOrgan,
            PlayerAction.Implant => organ is { Implanted: false },
            PlayerAction.Detach detach => soldier is { Released: false, Online: false } &&
                soldier.ControllerId == detach.ControllerId && InReach(detach.ControllerId),
            PlayerAction.Leave => Position == map.Exit,
            _ => false
        };
    }

    private bool CanThrow(PlayerAction.Throw toss)
    {
        if (pending is not { Effect: CardEffect.Throw } || heat.Find(toss.TargetId) is not { } body ||
            !body.Tags.HasFlag(ThermalTags.Corpse) || body.PositionId != Position)
            return false;

        string landing = toss.Destination;
        // 冰面是地形，不占用投掷位置。行动完成时重新检查移动中的生物与冰路。
        return !string.IsNullOrWhiteSpace(landing) && landing != Position && landing != predator?.Position && landing != soldier?.Position &&
            map!.Passable(landing, heat) && map.InRange(Position, landing, pending.Range) &&
            !heat.Snapshot().Any(e => e.PositionId == landing && !e.IsIceBridge);
    }

    private void ApplyRoomAction(PlayerAction step, List<RunEvent> events)
    {
        switch (step)
        {
            case PlayerAction.Move move:
                MoveActor(Player, move.Destination, events);
                break;
            case PlayerAction.Throw toss:
                heat.Move(toss.TargetId, toss.Destination);
                events.Add(new(Tick, EventKind.Thrown, Player, toss.TargetId, 0, 1, toss.CardId,
                    FromPosition: Position, ToPosition: toss.Destination));
                break;
            case PlayerAction.Eat eat:
                Eat(Player, eat.TargetId, events);
                break;
            case PlayerAction.Harvest cut:
                heat.ExtractOrgan(cut.TargetId);
                organ = new(cut.TargetId, false);
                events.Add(new(Tick, EventKind.Harvested, Player, cut.TargetId, 1, 0));
                break;
            case PlayerAction.Implant:
                organ = organ! with { Implanted = true };
                events.Add(new(Tick, EventKind.Implanted, Player, organ.SourceId, 0, 1));
                break;
            case PlayerAction.Detach:
                ReleaseSoldier(events);
                break;
            case PlayerAction.Leave:
                RoomComplete = true;
                events.Add(new(Tick, EventKind.Left, Player, Position, 0, 1));
                break;
        }
    }

    private bool CanEat(string position, string target) =>
        heat.Find(target) is { IsEdible: true } food && map!.Near(position, food.PositionId)
        && map.Passable(food.PositionId, heat);

    // 双方均在完成时复核同一份食物，成功后立即移除实例。
    private void Eat(string actor, string id, List<RunEvent> events)
    {
        int nutrition = heat.Get(id).Cooking == CookingStage.Cooked ? 3 : 1;
        heat.Remove(id);
        bool isPlayer = actor == Player;
        int before = isPlayer ? HitPoints : predator!.HitPoints;
        int limit = isPlayer ? maxHitPoints : map!.Predator!.MaxHitPoints;
        int after = before + Math.Min(limit - before, nutrition);
        events.Add(new(Tick, EventKind.Ate, actor, id, before, after));
        if (isPlayer)
            HitPoints = after;
        else
        {
            predator = predator! with { HitPoints = after, SatedUntil = checked(Tick + 50) };
            events.Add(new(Tick, EventKind.Sated, actor, id, 0, 50));
        }
    }

    private void Damage(string source, int amount, bool isHeat, List<RunEvent> events)
    {
        int before = HitPoints;
        if (isHeat && organ is { Implanted: true })
            amount = Math.Max(0, amount - 1);
        HitPoints = Math.Max(0, before - amount);
        events.Add(new(Tick, EventKind.Damage, source, Player, before, HitPoints));
    }

    private void MoveActor(string actor, string destination, List<RunEvent> events, bool retreat = false)
    {
        bool safe = map!.Crossing(destination) == null;
        string from;
        if (actor == Player)
        {
            from = Position;
            Position = destination;
            if (heat.Find(heartId) != null)
                heat.Move(heartId, destination);
            if (safe)
                lastBank = destination;
        }
        else
        {
            from = predator!.Position;
            predator = predator with { Position = destination, LastBank = safe ? destination : predator.LastBank };
        }
        events.Add(new(Tick, retreat ? EventKind.Retreated : EventKind.Moved, actor, destination, 0, 1,
            FromPosition: from));
    }

    private void Evacuate(string position, List<RunEvent> events)
    {
        var crossing = map!.Crossing(position)!;
        if (Position == position)
            MoveActor(Player, lastBank, events, true);
        if (predator?.Position == position)
            MoveActor(predator.Id, predator.LastBank, events, true);

        // 首次载入就在冰上的物件没有来路，退回模板指定的岸。
        foreach (var entity in heat.Snapshot())
        {
            if (entity.PositionId != position || entity.InstanceId == crossing.WaterId)
                continue;
            heat.Move(entity.InstanceId, crossing.SafeBank);
            if (soldier?.ControllerId == entity.InstanceId)
                soldier = soldier with { Position = crossing.SafeBank };
            events.Add(new(Tick, EventKind.Retreated, entity.InstanceId, crossing.SafeBank, 0, 1,
                FromPosition: position));
        }
    }
}
