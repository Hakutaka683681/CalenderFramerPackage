using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Constants;

public sealed record FontStylePreset(
    FontStyleId Id,
    string Label,
    string CssStack,
    string RegularFileName,
    string MediumFileName,
    string BoldFileName,
    string? FallbackRegularFileName = null,
    string? FallbackMediumFileName = null,
    string? FallbackBoldFileName = null)
{
    public string GetFileNameForWeight(int weight) => weight switch
    {
        >= 600 => BoldFileName,
        >= 500 => MediumFileName,
        _ => RegularFileName
    };

    public string? GetFallbackFileNameForWeight(int weight) => weight switch
    {
        >= 600 => FallbackBoldFileName,
        >= 500 => FallbackMediumFileName,
        _ => FallbackRegularFileName
    };
}
