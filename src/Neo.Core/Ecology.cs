namespace Neo.Core;

internal sealed partial class RunState
{
    private ScheduledEffect Schedule(int delay, WorldEffect effect)
    {
        var item = new ScheduledEffect(checked(Tick + delay), effect);
        timeline.Enqueue(item, (item.Tick, nextOrder++));
        return item;
    }

    private void ResolveRoomEffect(WorldEffect effect, List<RunEvent> events)
    {
        switch (effect)
        {
            case WorldEffect.Generate generator when map != null:
                if (heat.Find(generator.SourceId) is not { } source ||
                    !source.Tags.HasFlag(ThermalTags.HeatGenerator))
                    break;
                if (source.Heat < source.Capacity)
                    ResolveHeat(HeatTransfer.Generate(source.InstanceId), events);
                Schedule(map.GeneratorTicks, generator);
                break;
            case WorldEffect.PredatorTurn turn when predator?.Id == turn.ActorId:
                ResolvePredator(turn, events);
                break;
            case WorldEffect.ForcedAttack attack when soldier is { Online: true } &&
                attack.SoldierId == soldier.Id && attack.ShutdownNumber == soldier.ShutdownNumber:
                if (map!.Near(soldier.Position, Position))
                    Damage(soldier.Id, map.Soldier!.Damage, false, events);
                else
                    events.Add(new(Tick, EventKind.Missed, soldier.Id, Player, 0, 0));
                if (HitPoints > 0)
                    ArmSoldier(events);
                break;
            case WorldEffect.CoolController cooldown:
                CoolController(cooldown, events);
                break;
        }
    }

    private void OnHeatChanged(HeatChange change, List<RunEvent> events)
    {
        if (map == null)
            return;
        if (change.Rule == HeatRule.Thaw)
            Evacuate(heat.Get(change.TargetId).PositionId, events);
        if (soldier is { Released: false } && change.TargetId == soldier.ControllerId &&
            change.Rule == HeatRule.Deposit && change.Before < 2 && change.After >= 2)
            Shutdown(events);
    }

    private void ArmSoldier(List<RunEvent>? events)
    {
        var intent = Schedule(map!.Soldier!.AttackTicks, new WorldEffect.ForcedAttack(soldier!.Id, soldier.ShutdownNumber));
        events?.Add(new(Tick, EventKind.Intent, soldier.Id, Player, 0, map.Soldier.AttackTicks, Intent: intent));
    }

    private void CancelAttack(List<RunEvent>? events)
    {
        var attacks = timeline.UnorderedItems.Select(x => x.Element)
            .Where(x => x.Effect is WorldEffect.ForcedAttack attack && attack.SoldierId == soldier!.Id).ToArray();
        foreach (var attack in attacks)
        {
            timeline.Remove(attack, out _, out _);
            events?.Add(new(Tick, EventKind.AttackCancelled, soldier!.Id, Player, 1, 0));
        }
    }

    private void Shutdown(List<RunEvent>? events)
    {
        var guard = soldier!;
        int generation = checked(guard.ShutdownNumber + 1);
        var timer = Schedule(20, new WorldEffect.CoolController(guard.ControllerId, generation));
        soldier = guard with { RestartTick = timer.Tick, ShutdownNumber = generation };
        events?.Add(new(Tick, EventKind.Shutdown, guard.ControllerId, guard.Id, guard.ShutdownNumber, generation));
        CancelAttack(events);
    }

    private void CoolController(WorldEffect.CoolController timer, List<RunEvent> events)
    {
        // 重新吸热再放热可能产生第二次停机。旧计时器连散热也不得触发。
        if (soldier == null || timer.ControllerId != soldier.ControllerId ||
            timer.ShutdownNumber != soldier.ShutdownNumber || soldier.RestartTick != Tick)
            return;
        if (heat.Find(timer.ControllerId) is { Heat: > 0 })
            ResolveHeat(HeatTransfer.Cool(timer.ControllerId), events);
        if (timer.ShutdownNumber != soldier.ShutdownNumber)
            return;
        soldier = soldier with { RestartTick = null };
        if (soldier.Released || heat.Find(timer.ControllerId) == null)
            return;
        events.Add(new(Tick, EventKind.Restarted, timer.ControllerId, soldier.Id, 0, 1));
        ArmSoldier(events);
        if (map!.Near(Position, soldier.Position))
            newThreat = true;
    }

    private void ReleaseSoldier(List<RunEvent> events)
    {
        soldier = soldier! with { Released = true };
        CancelAttack(events);
        events.Add(new(Tick, EventKind.Released, soldier.ControllerId, soldier.Id, 1, 0));
    }

    private void DecidePredator(List<RunEvent>? events, PredatorAction? previous = null)
    {
        var animal = predator!;
        var spec = map!.Predator!;
        int delay = spec.ActionTicks;
        var action = PredatorAction.Rest;
        string? target = null;
        string? destination = null;
        if (animal.SatedUntil > Tick)
        {
            action = PredatorAction.Wake;
            delay = checked((int)(animal.SatedUntil - Tick));
        }
        else
        {
            var routes = map.Routes(animal.Position, heat);
            var food = heat.Snapshot().Where(e => e.IsEdible && routes.ContainsKey(e.PositionId))
                .OrderBy(e => routes[e.PositionId].Distance)
                .ThenBy(e => e.InstanceId, StringComparer.Ordinal).FirstOrDefault();

            if (food != null)
            {
                target = food.InstanceId;
                var route = routes[food.PositionId];
                action = route.Distance <= 1 ? PredatorAction.Eat : PredatorAction.Move;
                if (action == PredatorAction.Move)
                    destination = route.Next;
            }
            else if (routes.TryGetValue(Position, out var player) && player.Distance <= spec.Sight)
            {
                target = Player;
                action = player.Distance <= 1 ? PredatorAction.Attack : PredatorAction.Move;
                if (action == PredatorAction.Move)
                    destination = player.Next;
            }
        }

        var intent = Schedule(delay, new WorldEffect.PredatorTurn(animal.Id, action, target, destination));
        events?.Add(new(Tick, EventKind.Intent, animal.Id, target ?? animal.Id, 0, delay, Intent: intent));
        if (events != null && action == PredatorAction.Attack && previous != PredatorAction.Attack)
        {
            newThreat = true;
            events.Add(new(Tick, EventKind.Threat, animal.Id, Player, 0, 1));
        }
    }

    private void ResolvePredator(WorldEffect.PredatorTurn turn, List<RunEvent> events)
    {
        var animal = predator!;
        bool missed = false;
        switch (turn.Action)
        {
            case PredatorAction.Move:
                // 只执行已公开的一步。目标消失或路断时不在完成瞬间偷换目标。
                if ((turn.TargetId == Player || heat.Find(turn.TargetId!)?.IsEdible == true) &&
                    map!.Adjacent(animal.Position, turn.Destination!) && map.Passable(turn.Destination!, heat))
                    MoveActor(animal.Id, turn.Destination!, events);
                else
                    missed = true;
                break;
            case PredatorAction.Eat:
                if (CanEat(animal.Position, turn.TargetId!))
                    Eat(animal.Id, turn.TargetId!, events);
                else
                    missed = true;
                break;
            case PredatorAction.Attack:
                if (map!.Near(animal.Position, Position))
                    Damage(animal.Id, map.Predator!.Damage, false, events);
                else
                    missed = true;
                break;
            case PredatorAction.Wake:
                predator = animal with { SatedUntil = 0 };
                events.Add(new(Tick, EventKind.Awoke, animal.Id, animal.Id, 1, 0));
                break;
        }
        if (missed)
            events.Add(new(Tick, EventKind.Missed, animal.Id, turn.TargetId!, 0, 0));
        if (HitPoints > 0)
            DecidePredator(events, turn.Action);
    }
}
