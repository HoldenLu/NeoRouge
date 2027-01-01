namespace Neo.Core;

internal sealed partial class RunState
{
    // 不可变牌和敌人定义跨预览共享，只有活跃敌人列表需要复制。
    private sealed class Encounter(Relic relic, uint seed, Technique[] library)
    {
        public readonly Relic Relic = relic;
        public readonly uint Seed = seed;
        public Technique[] Library = library;
        public List<Opponent> Units = [];
        public int Stage = 1, Block, Shards, Left, Right, Dark, Counter;
        public Shape Form;
        public bool Reflect;
        public PlayMode Mode;
        public Encounter Copy()
        {
            var copy = (Encounter)MemberwiseClone();
            copy.Units = [.. Units];
            return copy;
        }
    }

    private Encounter? battle;
    private Encounter Fight => battle!;
    public BattleView? Battle => battle is not { } b ? null : new(b.Relic, b.Mode, b.Stage, b.Library.Length,
        HitPoints, ActionPoints, b.Block, b.Shards, b.Form, b.Left, b.Right, b.Dark, b.Counter,
        b.Reflect, b.Units.ToArray(), Tick, b.Mode == PlayMode.Exploration && b.Stage < Trial.Stages
            ? Rewards(b) : []);

    private static Technique[] Rewards(Encounter b)
    {
        var pool = Trial.Pool(b.Relic);
        int offset = (int)((b.Seed + (uint)b.Stage) % (uint)pool.Length);
        return pool.Skip(offset).Concat(pool.Take(offset)).Take(3).ToArray();
    }

    public void StartBattle(Relic relic, uint seed, Foe[] foes, Technique[] cards, int stage = 1)
    {
        if (foes.Length == 0 || foes.Any(f => f.Interval < 1 || f.Life < 1 || f.Pattern.Count == 0))
            throw new ArgumentException("敌人需要正数生命、间隔和有效意图");
        battle = new(relic, seed, [.. cards]) { Stage = stage };
        if (relic == Relic.Cannon)
            Fight.Left = Fight.Right = Trial.Magazine;
        ActionPoints = Trial.Energy;
        Deck = new(cards.Select((c, i) => new ActionCard($"card-{i}", c.TimeCost, Skill: c)),
            unchecked(seed + 7919u * (uint)stage), shuffle: true);
        for (int i = 0; i < foes.Length; i++)
        {
            var foe = foes[i] with { Pattern = Array.AsReadOnly(foes[i].Pattern.ToArray()) };
            string id = $"wave-{stage}-{i}";
            var intent = Schedule(foe.Interval, new WorldEffect.EnemyTurn(id));
            Fight.Units.Add(new(id, foe, intent.Tick, foe.Life));
        }
    }

    public bool ContinueTrial(int reward)
    {
        if (Battle is not { Mode: PlayMode.Exploration } view || view.Stage >= Trial.Stages ||
            reward < -1 || reward >= view.Rewards.Count || HitPoints == 0)
            return false;
        var b = Fight;
        if (reward >= 0)
            b.Library = [.. b.Library, view.Rewards[reward]];
        StartBattle(b.Relic, b.Seed, Trial.Wave(b.Stage + 1), b.Library, b.Stage + 1);
        return true;
    }

    private void Log(List<RunEvent> events, EventKind kind, string source, string target, string text,
        int before = 0, int after = 0) =>
        events.Add(new(Tick, kind, source, target, before, after, pending?.InstanceId, Frame: Battle, Detail: text));

    private StopReason ResolveBattle(PlayerAction step, List<RunEvent> events, out bool finished)
    {
        finished = false;
        var b = Fight;
        if (b.Mode != PlayMode.Combat)
            return StopReason.RoomCompleted;
        var play = step as PlayerAction.Play;
        bool end = step is PlayerAction.EndTurn;
        int cost = Trial.Recovery;
        if (end)
            Deck.DiscardHand(retain: true);
        else
        {
            if (play == null || Deck.Find(play.CardId) is not { Skill: { } skill } card ||
                skill.EnergyCost > ActionPoints || (skill.Art == Art.Shot && (skill.Barrel < 0 ? b.Left : b.Right) < 1) ||
                (skill.Art == Art.Reload && b.Left == Trial.Magazine && b.Right == Trial.Magazine))
                return StopReason.CardUnavailable;
            if (skill.Targeted && !b.Units.Any(u => u.Id == play.TargetId && u.Hp > 0))
                return StopReason.InvalidTarget;
            pending = card;
            Deck.Reserve(card);
            ActionPoints -= card.EnergyCost;
            cost = card.TimeCost;
            Log(events, EventKind.Started, Player, play.TargetId, skill.Name);
        }

        // 每个时点先记录倒计时。玩家动作完成时先结算其效果，然后按原调度序号处理同刻敌人。
        bool invalid = false;
        for (int remaining = cost; remaining >= 0; remaining--)
        {
            if (remaining != cost)
            {
                Tick = checked(Tick + 1);
                Log(events, EventKind.Pulse, Player, "", "");
            }
            if (remaining == 0 && pending is { } active)
            {
                int index = b.Units.FindIndex(u => u.Id == play!.TargetId && u.Hp > 0);
                invalid = active.Skill!.Targeted && index < 0;
                if (!invalid)
                    ApplySkill(active.Skill, index, events);
                Deck.Discard(active);
                Log(events, invalid ? EventKind.Interrupted : EventKind.Completed, Player, play!.TargetId,
                    invalid ? "目标失效 · 停队" : active.Skill.Name);
                pending = null;
                finished = !invalid;
            }
            Drain((Tick, long.MaxValue), events);
            if (HitPoints == 0)
                return StopReason.PlayerDied;
        }
        if (b.Units.All(u => u.Hp == 0))
        {
            b.Mode = PlayMode.Exploration;
            timeline.Clear();
            Deck = new([], b.Seed);
            return StopReason.RoomCompleted;
        }
        if (invalid)
            return StopReason.Interrupted;
        if (end)
        {
            b.Counter = b.Block = 0;
            b.Reflect = false;
            ActionPoints = Trial.Energy;
            Deck.DrawHand(Deck.Hand.Count + Trial.Draw);
            Log(events, EventKind.Recovered, Player, Player, "换手");
            finished = true;
            return StopReason.TurnEnded;
        }
        return newThreat ? StopReason.NewThreat : StopReason.Completed;
    }

    private void ApplySkill(Technique skill, int index, List<RunEvent> events)
    {
        var b = Fight;
        int power = skill.Power, block = skill.Block;
        bool ignited = false;
        if (skill.Shape != Shape.None)
        {
            if (b.Form == skill.Shape)
            {
                if (power > 0) power += 2;
                else block += 2;
            }
            else if (b.Form != Shape.None)
                b.Shards++;
            b.Form = skill.Shape;
        }
        switch (skill.Art)
        {
            case Art.Gather: b.Shards += 2; break;
            case Art.Channel:
                int spent = Math.Min(b.Shards, 4);
                b.Shards -= spent;
                power += spent * 2;
                break;
            case Art.Pierce:
                if (b.Units[index].Guard > 0) b.Shards++;
                break;
            case Art.Strip:
                var unit = b.Units[index];
                b.Units[index] = unit with { Guard = Math.Max(0, unit.Guard - 4) };
                break;
            case Art.Bash: power = Math.Min(20, b.Block); break;
            case Art.Shot:
                if (skill.Barrel < 0) b.Left--; else b.Right--;
                b.Units[index] = b.Units[index] with { Lava = b.Units[index].Lava + 1 };
                break;
            case Art.Reload: b.Left = b.Right = Trial.Magazine; break;
            case Art.Ignite:
                ignited = b.Units[index].Lava > 0;
                power += b.Units[index].Lava * 5;
                b.Units[index] = b.Units[index] with { Lava = 0 };
                break;
            case Art.Counter: b.Counter += 5; break;
            case Art.Reflect: b.Reflect = true; break;
            case Art.Release: power += b.Dark * 2; b.Dark = 0; break;
        }
        b.Shards = Math.Min(6, b.Shards);
        if (block > 0)
        {
            b.Block += block;
            Log(events, EventKind.Guard, Player, Player, $"格挡 +{block}", b.Block - block, b.Block);
        }
        if (skill.Targeted)
            Strike(index, power, events, skill.Art == Art.Pierce, ignited: ignited);
    }

    private void Strike(int index, int power, List<RunEvent> events, bool pierce = false, bool riposte = false, bool ignited = false)
    {
        var b = Fight;
        var u = b.Units[index];
        int blocked = pierce ? 0 : Math.Min(power, u.Guard);
        int damage = Math.Min(u.Hp, power - blocked);
        var next = u with
        {
            Hp = u.Hp - damage,
            Guard = u.Guard - blocked,
            Strain = u.Intent.BreakAt > 0 ? u.Strain + damage : 0
        };
        b.Units[index] = next;
        Log(events, riposte ? EventKind.Riposte : EventKind.Strike, Player, u.Id,
            $"{(riposte ? "反击 " : "")}−{damage}" + (blocked > 0 ? $" 挡{blocked}" : ""), u.Hp, next.Hp);
        if (next.Hp == 0)
        {
            CancelIntent(u);
            heat.Add(new(u.Id, u.Type.Name, $"wave-{b.Stage}", ignited ? 2 : 0, 6,
                ThermalTags.Corpse | ThermalTags.Cookable | ThermalTags.HeatSensitiveOrgan));
            Log(events, EventKind.Slain, Player, u.Id, "击倒");
        }
        else if (u.Intent.BreakAt > 0 && next.Strain >= u.Intent.BreakAt)
        {
            CancelIntent(u);
            Reschedule(index);
            Log(events, EventKind.Broken, Player, u.Id, "破势 · 取消重击");
        }
    }

    private void CancelIntent(Opponent unit)
    {
        timeline.Remove(new ScheduledEffect(unit.Due, new WorldEffect.EnemyTurn(unit.Id)), out _, out _);
    }

    private void Reschedule(int index)
    {
        var unit = Fight.Units[index];
        var due = Schedule(unit.Type.Interval, new WorldEffect.EnemyTurn(unit.Id));
        Fight.Units[index] = unit with { Due = due.Tick, Phase = unit.Phase + 1, Strain = 0 };
    }

    private void EnemyAct(string id, List<RunEvent> events)
    {
        var b = Fight;
        int index = b.Units.FindIndex(u => u.Id == id && u.Hp > 0 && u.Due == Tick);
        if (index < 0) return;
        var unit = b.Units[index];
        var move = unit.Intent;
        b.Units[index] = unit with { Guard = move.Guard };
        for (int i = 0; i < move.Hits && b.Units[index].Hp > 0; i++)
        {
            int old = HitPoints, blocked = Math.Min(b.Block, move.Damage);
            b.Block -= blocked;
            HitPoints = Math.Max(0, old - move.Damage + blocked);
            if (b.Relic == Relic.Armor)
                b.Dark = Math.Min(12, b.Dark + old - HitPoints + blocked / 2);
            Log(events, EventKind.Damage, id, Player, $"{move.Name} −{old - HitPoints}" +
                (blocked > 0 ? $" 挡{blocked}" : ""), old, HitPoints);
            if (HitPoints == 0) return;
            int retaliation = b.Counter + (b.Reflect ? move.Damage / 2 : 0);
            if (retaliation > 0 && move.Damage > 0)
                Strike(index, retaliation, events, riposte: true);
        }
        if (b.Units[index].Hp > 0)
            Reschedule(index);
    }
}
