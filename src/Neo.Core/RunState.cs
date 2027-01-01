namespace Neo.Core;

internal sealed partial class RunState
{
    private const int MaxPoints = 3;
    private const int StandardDuration = 10;
    private const string Player = "player";

    private readonly HeatSimulation heat;
    private readonly string heartId;
    private readonly PriorityQueue<ScheduledEffect, (long Tick, long Order)> timeline = new();
    private long nextOrder;
    // 只暂停本次提交，玩家重排时不继承上一轮的暂停标记。
    private bool newThreat;
    private ActionCard? pending;

    public long Tick { get; private set; }
    public int ActionPoints { get; private set; } = MaxPoints;
    public int HitPoints { get; private set; }
    public Deck Deck { get; private set; }

    public RunState(HeatSimulation heat, Deck deck, IEnumerable<ScheduledEffect> scheduled,
        int hitPoints, string heartId, RoomDefinition? room, int maxHitPoints)
    {
        this.heat = heat;
        this.heartId = heartId;
        Deck = deck;
        HitPoints = hitPoints;
        ArgumentOutOfRangeException.ThrowIfLessThan(maxHitPoints, hitPoints);
        this.maxHitPoints = maxHitPoints;
        foreach (var item in scheduled)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(item.Tick);
            if (item.Effect is WorldEffect.DamagePlayer damage)
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(damage.Amount);
            timeline.Enqueue(item, (item.Tick, nextOrder++));
        }
        if (room != null)
        {
            map = new RoomMap(room, heat);
            InitializeRoom();
        }
    }

    public RunState(RunState original, bool preview, out bool hidden)
    {
        battle = original.battle?.Copy();
        Tick = original.Tick;
        ActionPoints = original.ActionPoints;
        HitPoints = original.HitPoints;
        nextOrder = original.nextOrder;
        pending = original.pending;
        heartId = original.heartId;
        heat = original.heat.Copy();
        Deck = new Deck(original.Deck);
        map = original.map;
        maxHitPoints = original.maxHitPoints;
        Position = original.Position;
        lastBank = original.lastBank;
        organ = original.organ;
        predator = original.predator;
        soldier = original.soldier;
        RoomComplete = original.RoomComplete;

        // 预览只结算已公开的意图，隐藏行动的间接结果也不能暴露。
        hidden = false;
        foreach (var (item, priority) in original.timeline.UnorderedItems)
        {
            if (preview && !item.IsPublic)
                hidden = true;
            else
                timeline.Enqueue(item, priority);
        }
    }

    public IReadOnlyList<ThermalEntity> VisibleEntities() => heat.Snapshot();

    public RunSnapshot Snapshot() => new(Tick, ActionPoints, HitPoints, VisibleEntities(),
        Deck.Hand.ToArray(), Deck.DrawCount, Deck.DiscardCount, pending, timeline.UnorderedItems
            .Where(entry => entry.Element.IsPublic)
            .OrderBy(entry => entry.Priority)
            .Select(entry => entry.Element).ToArray(), RoomView(), Battle);

    public StopReason Resolve(PlayerAction step, List<RunEvent> events, out HeatFailure failure, out bool finished)
    {
        failure = HeatFailure.None;
        finished = false;
        if (battle != null)
            return ResolveBattle(step, events, out finished);
        if (step is PlayerAction.Play)
            return StopReason.InvalidTarget;
        if (step is PlayerAction.EndTurn)
        {
            var recovery = Recover(events);
            finished = HitPoints > 0;
            return recovery;
        }

        string? cardId = step switch
        {
            PlayerAction.Transfer transferAction => transferAction.CardId,
            PlayerAction.Throw toss => toss.CardId,
            _ => null
        };
        if (cardId != null)
        {
            pending = Deck.Find(cardId);
            if (pending == null)
                return StopReason.CardUnavailable;
        }
        if (!CanPerform(step))
            return StopReason.InvalidTarget;
        HeatTransfer? transfer = null;
        if (step is PlayerAction.Transfer action)
        {
            if (pending?.Effect == CardEffect.Throw ||
                (pending?.Effect == CardEffect.Absorb && action.ToId != heartId) ||
                (pending == null && action.FromId != heartId && action.ToId != heartId))
                return StopReason.InvalidTarget;

            int amount = organ is { Implanted: true } && action.ToId == heartId ? 1 : HeatTransfer.StandardAmount;
            transfer = new HeatTransfer(Player, action.FromId, action.ToId, amount);
            failure = heat.Validate(transfer);
            if (failure != HeatFailure.None)
                return StopReason.InvalidTarget;
        }

        string target = step switch
        {
            PlayerAction.Move move => move.Destination,
            PlayerAction.Throw toss => toss.TargetId,
            PlayerAction.Implant => organ!.SourceId,
            PlayerAction.Leave => map!.Exit,
            PlayerAction.Eat eat => eat.TargetId,
            PlayerAction.Harvest harvest => harvest.TargetId,
            PlayerAction.Detach detach => detach.ControllerId,
            _ => transfer?.ToId ?? Player
        };
        events.Add(new(Tick, EventKind.Started, Player, target, ActionPoints, ActionPoints - 1, pending?.InstanceId));
        ActionPoints--;
        if (pending is not null)
        {
            Deck.Reserve(pending);
            events.Add(new(Tick, EventKind.CardPending, Player, pending.InstanceId, Deck.Hand.Count + 1, Deck.Hand.Count));
        }

        Advance(pending?.DurationTicks ?? StandardDuration, events);
        if (HitPoints == 0)
            return StopReason.PlayerDied;

        bool interrupted = !CanPerform(step);
        if (!interrupted && transfer is not null)
        {
            failure = ResolveHeat(transfer, events);
            interrupted = failure != HeatFailure.None;
        }
        else if (!interrupted)
            ApplyRoomAction(step, events);
        if (pending is not null)
        {
            if (interrupted)
            {
                Deck.Return(pending);
                events.Add(new(Tick, EventKind.CardReturned, Player, pending.InstanceId, Deck.Hand.Count - 1, Deck.Hand.Count));
            }
            else
            {
                Deck.Discard(pending);
                events.Add(new(Tick, EventKind.CardDiscarded, Player, pending.InstanceId, Deck.DiscardCount - 1, Deck.DiscardCount));
            }
        }

        events.Add(new(Tick, interrupted ? EventKind.Interrupted : EventKind.Completed,
            Player, target, ActionPoints, ActionPoints, pending?.InstanceId));
        pending = null;
        // 恢复期间可能死亡，不能用最终停队原因反推之前的动作是否完成。
        finished = !interrupted;
        if (RoomComplete)
            return StopReason.RoomCompleted;
        // 推进期间新排入的同刻行动，其序号晚于玩家，须在下一次下令前结清。
        Drain((Tick, long.MaxValue), events);
        if (HitPoints == 0)
            return StopReason.PlayerDied;
        var stop = ActionPoints == 0 ? Recover(events) : StopReason.Completed;
        if (HitPoints == 0)
            return StopReason.PlayerDied;
        if (interrupted)
            return StopReason.Interrupted;
        return newThreat ? StopReason.NewThreat : stop;
    }

    private StopReason Recover(List<RunEvent> events)
    {
        int hand = Deck.Hand.Count;
        Deck.DiscardHand();
        if (hand > 0)
            events.Add(new(Tick, EventKind.HandDiscarded, Player, Player, hand, 0));
        Advance(StandardDuration, events);
        if (HitPoints == 0)
            return StopReason.PlayerDied;

        events.Add(new(Tick, EventKind.Recovered, Player, Player, ActionPoints, MaxPoints));
        ActionPoints = MaxPoints;
        Deck.DrawHand();
        if (Deck.Hand.Count > 0)
            events.Add(new(Tick, EventKind.Drew, Player, Player, 0, Deck.Hand.Count));
        Drain((Tick, long.MaxValue), events);
        if (HitPoints == 0)
            return StopReason.PlayerDied;
        return newThreat ? StopReason.NewThreat : StopReason.TurnEnded;
    }

    private void Advance(int duration, List<RunEvent> events)
    {
        // 玩家一次只提交一步。用该步的完成键作边界，同刻先入队者先完成。
        var deadline = (Tick: checked(Tick + duration), Order: nextOrder++);
        Drain(deadline, events);
        if (HitPoints > 0)
            Tick = deadline.Tick;
    }

    private void Drain((long Tick, long Order) deadline, List<RunEvent> events)
    {
        while (timeline.TryPeek(out var item, out var key) && key.CompareTo(deadline) < 0)
        {
            timeline.Dequeue();
            Tick = key.Tick;
            switch (item.Effect)
            {
                case WorldEffect.EnemyTurn enemy:
                    EnemyAct(enemy.Id, events);
                    break;
                case WorldEffect.DamagePlayer damage:
                    Damage(damage.SourceId, damage.Amount, damage.IsHeat, events);
                    break;
                case WorldEffect.RemoveTarget remove:
                    if (heat.Find(remove.TargetId) is { } removed && heat.Remove(remove.TargetId))
                    {
                        events.Add(new(Tick, EventKind.TargetRemoved, remove.SourceId, remove.TargetId, 1, 0));
                        if (map?.Crossing(removed.PositionId)?.WaterId == remove.TargetId)
                            Evacuate(removed.PositionId, events);
                        if (soldier is { Released: false } && soldier.ControllerId == remove.TargetId)
                            ReleaseSoldier(events);
                    }
                    break;
                case WorldEffect.Transfer transfer:
                    ResolveHeat(transfer.Command, events);
                    break;
                case WorldEffect.NewThreat threat:
                    newThreat = true;
                    events.Add(new(Tick, EventKind.Threat, threat.SourceId, Player, 0, 1));
                    break;
                default:
                    ResolveRoomEffect(item.Effect, events);
                    break;
            }
            if (HitPoints == 0)
                return;
        }
    }

    private HeatFailure ResolveHeat(HeatTransfer command, List<RunEvent> events)
    {
        var result = heat.Execute(command, Tick);
        events.Add(new(Tick, EventKind.HeatResolved, command.ActorId, command.ToId, 0, result.Transferred, Heat: result));
        foreach (var change in result.Changes)
            OnHeatChanged(change, events);
        return result.Failure;
    }
}
