namespace Neo.Core;

public sealed record IceCrossing(string WaterId, string SafeBank);

public sealed record PredatorSpec(string Id, string Position, int ActionTicks = 10,
    int Sight = 2, int Damage = 2, int HitPoints = 6, int MaxHitPoints = 6);

public sealed record SoldierSpec(string Id, string ControllerId, int AttackTicks = 20, int Damage = 2);

public sealed record RoomDefinition(string Exit, IReadOnlyList<(string A, string B)> Edges,
    IReadOnlyList<IceCrossing>? Crossings = null, PredatorSpec? Predator = null,
    SoldierSpec? Soldier = null, int GeneratorTicks = 10);

public sealed record PredatorState(string Id, string Position, string LastBank, int HitPoints, long SatedUntil);
public sealed record SoldierState(string Id, string Position, string ControllerId,
    bool Released = false, long? RestartTick = null, int ShutdownNumber = 0)
{
    public string? AttachedTo => Released ? null : Id;
    public bool Online => !Released && RestartTick == null;
}

public sealed record OrganState(string SourceId, bool Implanted);

public sealed record RoomSnapshot(string Position, string LastBank, string Exit, bool Complete,
    int MaxHitPoints, OrganState? Organ, PredatorState? Predator, SoldierState? Soldier);

public enum PredatorAction { Move, Eat, Attack, Rest, Wake }

// 构造时复制邻接关系，预览和正式模拟共享静态地图。冰路通行性始终从当前热量读取。
internal sealed class RoomMap
{
    private readonly Dictionary<string, SortedSet<string>> edges = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IceCrossing> crossings = new(StringComparer.Ordinal);

    public string Exit { get; }
    public int GeneratorTicks { get; }
    public PredatorSpec? Predator { get; }
    public SoldierSpec? Soldier { get; }

    public RoomMap(RoomDefinition room, HeatSimulation heat)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(room.Exit);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(room.GeneratorTicks);
        Exit = room.Exit;
        GeneratorTicks = room.GeneratorTicks;
        Predator = room.Predator;
        Soldier = room.Soldier;
        edges[Exit] = new(StringComparer.Ordinal);
        foreach (var (a, b) in room.Edges)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(a);
            ArgumentException.ThrowIfNullOrWhiteSpace(b);
            if (a == b)
                throw new ArgumentException("移动边必须连接不同位置。");
            edges.TryAdd(a, new(StringComparer.Ordinal));
            edges.TryAdd(b, new(StringComparer.Ordinal));
            edges[a].Add(b);
            edges[b].Add(a);
        }

        foreach (var entity in heat.Snapshot())
        {
            if (!edges.ContainsKey(entity.PositionId))
                throw new ArgumentException($"实体 {entity.InstanceId} 所在位置不在地图内。");
            if (!entity.Tags.HasFlag(ThermalTags.Freezable))
                continue;
            var crossing = room.Crossings?.SingleOrDefault(x => x.WaterId == entity.InstanceId);
            if (crossing == null || !Adjacent(entity.PositionId, crossing.SafeBank))
                throw new ArgumentException($"水域 {entity.InstanceId} 缺少相邻的安全岸。");
            crossings.Add(entity.PositionId, crossing);
        }
        if (crossings.Count != (room.Crossings?.Count ?? 0) ||
            crossings.Values.Any(c => crossings.ContainsKey(c.SafeBank)))
            throw new ArgumentException("冰路必须关联有效水域和陆地安全岸。");
    }

    public IceCrossing? Crossing(string position) => crossings.GetValueOrDefault(position);
    public bool Adjacent(string a, string b) => edges.TryGetValue(a, out var neighbors) && neighbors.Contains(b);
    public bool Near(string a, string b) => a == b || Adjacent(a, b);

    // 投掷按边数限制射程，可以越过尚未冻结的水域，落点仍须可站立。
    public bool InRange(string start, string destination, int range)
    {
        if (Near(start, destination))
            return true;
        return range > 1 && Routes(start, null).TryGetValue(destination, out var path) && path.Distance <= range;
    }

    public bool Passable(string position, HeatSimulation heat) =>
        edges.ContainsKey(position) && (Crossing(position) is not { } water || heat.Find(water.WaterId)?.IsIceBridge == true);

    public Dictionary<string, (int Distance, string Next)> Routes(string start, HeatSimulation? heat)
    {
        var routes = new Dictionary<string, (int Distance, string Next)>(StringComparer.Ordinal) { [start] = (0, start) };
        var queue = new Queue<string>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out string? here))
        {
            foreach (string next in edges[here])
            {
                if (routes.ContainsKey(next) || (heat != null && !Passable(next, heat)))
                    continue;
                var route = routes[here];
                routes[next] = (route.Distance + 1, here == start ? next : route.Next);
                queue.Enqueue(next);
            }
        }
        return routes;
    }
}
