using CalenderFramer.Core.Layout;

namespace CalenderFramer.Core.Models;

public sealed class CanvasConfig
{
    private string _backgroundColor = "#FFFFFF";

    public string PresetId { get; set; } = "a4";
    public double WidthMm { get; set; } = 210.0;
    public double HeightMm { get; set; } = 297.0;
    public PaperOrientation Orientation { get; set; } = PaperOrientation.Portrait;
    public int Dpi { get; set; } = 300;
    public DisplayUnit DisplayUnit { get; set; } = DisplayUnit.Mm;

    public string BackgroundColor
    {
        get => _backgroundColor;
        set => _backgroundColor = HexColor.Normalize(value, "#FFFFFF");
    }

    public double BleedMm { get; set; } = 0.0;

    public CanvasConfig Clone() => new()
    {
        PresetId = PresetId,
        WidthMm = WidthMm,
        HeightMm = HeightMm,
        Orientation = Orientation,
        Dpi = Dpi,
        DisplayUnit = DisplayUnit,
        BackgroundColor = BackgroundColor,
        BleedMm = BleedMm
    };
}
