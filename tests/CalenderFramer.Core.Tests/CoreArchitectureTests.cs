using CalenderFramer.Core.Constants;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Core.Tests;

public class CoreArchitectureTests
{
    [Fact]
    public void CoreAssembly_HasNoThirdPartyOrUiReferences()
    {
        var refs = typeof(AppConstants).Assembly.GetReferencedAssemblies()
            .Select(static r => r.Name ?? string.Empty)
            .ToArray();

        refs.Should().NotContain(name => name.StartsWith("Avalonia", StringComparison.OrdinalIgnoreCase));
        refs.Should().NotContain(name => name.StartsWith("SkiaSharp", StringComparison.OrdinalIgnoreCase));
        refs.Should().NotContain(name => name.StartsWith("CommunityToolkit", StringComparison.OrdinalIgnoreCase));
        refs.Should().OnlyContain(name =>
            name.StartsWith("System", StringComparison.Ordinal) ||
            name.StartsWith("netstandard", StringComparison.Ordinal) ||
            name.StartsWith("mscorlib", StringComparison.Ordinal));
    }
}
