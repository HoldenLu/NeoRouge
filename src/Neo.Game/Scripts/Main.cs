using Godot;
using Neo.Core;

namespace Neo.Game;

public partial class Main : Node2D
{
    private readonly RunSimulation simulation = Cave.Create(42);

    public override void _Ready()
    {
        var core = typeof(RunSimulation).Assembly;
        var snapshot = simulation.Snapshot();
        var revision = System.Environment.GetEnvironmentVariable("NEO_REVISION");
        if (!string.IsNullOrWhiteSpace(revision))
            GetWindow().Title = $"Neo · {revision}";
        GD.Print($"Neo.Game ready | {core.GetName().Name} | .NET {System.Environment.Version} | scale {GetViewport().GetScreenTransform().Scale}");
        GD.Print($"Revision {revision ?? "local"} | Core {core.ManifestModule.ModuleVersionId}");
        GD.Print($"Cave ready | {snapshot.Room!.Position} | tick {snapshot.Tick} | AP {snapshot.ActionPoints} | scheduled {snapshot.PublicTimeline.Count}");
    }
}
