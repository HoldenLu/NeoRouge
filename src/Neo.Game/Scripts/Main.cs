using Godot;
using System.Reflection;

namespace Neo.Game;

public partial class Main : Node2D
{
    public override void _Ready()
    {
        var core = Assembly.Load("Neo.Core");
        GD.Print($"Neo.Game ready | {core.GetName().Name} | .NET {System.Environment.Version} | scale {GetViewport().GetScreenTransform().Scale}");
    }
}
