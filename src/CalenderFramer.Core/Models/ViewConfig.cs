namespace CalenderFramer.Core.Models;

public sealed class ViewConfig
{
    public bool ShowPrintGuides { get; set; } = false;
    public double SafeMarginMm { get; set; } = 3.0;

    public ViewConfig Clone() => new()
    {
        ShowPrintGuides = ShowPrintGuides,
        SafeMarginMm = SafeMarginMm
    };
}
