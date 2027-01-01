namespace Neo.Core;

public sealed partial class RunSimulation
{
    private readonly uint seed;
    private RunState state;

    public RunSimulation(IEnumerable<ThermalEntity> entities, uint seed,
        IEnumerable<ActionCard>? deck = null, IEnumerable<ScheduledEffect>? timeline = null,
        IEnumerable<HeatReaction>? reactions = null, int hitPoints = 10, string heartId = "heart",
        RoomDefinition? room = null, int? maxHitPoints = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(hitPoints);
        ArgumentException.ThrowIfNullOrWhiteSpace(heartId);
        this.seed = seed;
        state = new RunState(new HeatSimulation(entities, reactions), new Deck(deck ?? [], seed),
            timeline ?? [], hitPoints, heartId, room, maxHitPoints ?? Math.Max(hitPoints, 10));
    }

    public RunSnapshot Snapshot() => state.Snapshot();

    public PlanResult Execute(params PlayerAction[] plan) => Run(plan, preview: false);
    public PlanResult Preview(params PlayerAction[] plan) => Run(plan, preview: true);

    private PlanResult Run(PlayerAction[] plan, bool preview)
    {
        var current = state;
        var events = new List<RunEvent>();
        int completed = 0;
        bool uncertain = false;
        HeatFailure failure = HeatFailure.None;
        if (plan.Length < 1 || plan.Length > (current.Battle == null ? 3 : 10) || plan.Any(step => step is null))
            return Result(StopReason.InvalidPlan);
        if (current.HitPoints == 0)
            return Result(StopReason.PlayerDied);
        if (current.RoomComplete)
            return Result(StopReason.RoomCompleted);

        foreach (var step in plan)
        {
            if (step is PlayerAction.Observe)
            {
                completed++;
                continue;
            }

            // 未开始的步骤只保留意图。每次从上一步稳定状态复制，发生异常时不提交该步。
            var next = new RunState(current, preview, out bool hidden);
            StopReason stop;
            bool finished;
            try
            {
                stop = next.Resolve(step, events, out failure, out finished);
            }
            catch (ReactionLimitException error)
            {
                if (!preview)
                    error.RunSeed = seed;
                error.Step = step;
                throw;
            }

            if (stop is StopReason.InvalidTarget or StopReason.CardUnavailable)
                return Result(stop);

            uncertain |= preview && hidden;
            current = next;
            if (!preview)
                state = current;
            if (finished)
                completed++;
            if (stop != StopReason.Completed)
                return Result(stop);
        }
        return Result(StopReason.Completed);

        PlanResult Result(StopReason stop) => new(stop, completed, current.Tick, current.ActionPoints,
            current.HitPoints, current.Deck.Hand.Count, events.AsReadOnly(), failure, uncertain, current.RoomView(),
            current.VisibleEntities(), current.Battle);
    }
}
