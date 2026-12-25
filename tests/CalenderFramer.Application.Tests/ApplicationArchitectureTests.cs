using CalenderFramer.Application.State;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Application.Tests;

public class ApplicationArchitectureTests
{
    [Fact]
    public void StateChangeScope_ContainsExpectedSixScopes()
    {
        Enum.GetNames<StateChangeScope>().Should().BeEquivalentTo(
        [
            "All",
            "PreviewOnly",
            "PhotoTransformLive",
            "SheetListOnly",
            "Inspector",
            "ToolbarOnly"
        ]);
    }

    [Fact]
    public void ApplicationAssembly_HasNoUiOrSkiaReferences()
    {
        var refs = typeof(StateChangeScope).Assembly.GetReferencedAssemblies()
            .Select(static r => r.Name ?? string.Empty)
            .ToArray();

        refs.Should().NotContain(name => name.StartsWith("Avalonia", StringComparison.OrdinalIgnoreCase));
        refs.Should().NotContain(name => name.StartsWith("SkiaSharp", StringComparison.OrdinalIgnoreCase));
        refs.Should().NotContain(name => name.StartsWith("CalenderFramer.Infrastructure", StringComparison.Ordinal));
        refs.Should().NotContain(name => name.StartsWith("CalenderFramer.Desktop", StringComparison.Ordinal));
    }
}
