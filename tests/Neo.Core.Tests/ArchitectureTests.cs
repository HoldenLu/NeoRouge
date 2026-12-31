using System.Reflection;
using Xunit;

namespace Neo.Core.Tests;

public class ArchitectureTests
{
    [Fact]
    public void CoreDoesNotReferenceGodotOrPresentation()
    {
        var core = Assembly.Load("Neo.Core");

        Assert.DoesNotContain(core.GetReferencedAssemblies(), dependency =>
            dependency.Name == "Neo.Game" ||
            dependency.Name!.StartsWith("Godot", StringComparison.OrdinalIgnoreCase));
    }
}
