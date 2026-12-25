using CalenderFramer.Core.Layout;

namespace CalenderFramer.Core.Models;

public sealed class LayoutConfig
{
    private string _photoBorderColor = "#CBD5E1";

    public LayoutTemplateId TemplateId { get; set; } = LayoutTemplateId.PhotoTop;
    public bool PhotoBorderless { get; set; } = false;
    public double PhotoRatio { get; set; } = 0.56;
    public double MarginMm { get; set; } = 10.0;
    public bool ShowSeparators { get; set; } = true;
    public double PhotoRadiusMm { get; set; } = 0.0;
    public double PhotoBorderWidthMm { get; set; } = 0.0;

    public string PhotoBorderColor
    {
        get => _photoBorderColor;
        set => _photoBorderColor = HexColor.Normalize(value, "#CBD5E1");
    }

    public CollagePresetId CollagePreset { get; set; } = CollagePresetId.Single;
    public bool ShowPhotoCaption { get; set; } = false;
    public bool AutoCaptionFromExif { get; set; } = true;
    public HorizontalTextAlign CaptionAlign { get; set; } = HorizontalTextAlign.Left;

    public LayoutConfig Clone() => new()
    {
        TemplateId = TemplateId,
        PhotoBorderless = PhotoBorderless,
        PhotoRatio = PhotoRatio,
        MarginMm = MarginMm,
        ShowSeparators = ShowSeparators,
        PhotoRadiusMm = PhotoRadiusMm,
        PhotoBorderWidthMm = PhotoBorderWidthMm,
        PhotoBorderColor = PhotoBorderColor,
        CollagePreset = CollagePreset,
        ShowPhotoCaption = ShowPhotoCaption,
        AutoCaptionFromExif = AutoCaptionFromExif,
        CaptionAlign = CaptionAlign
    };
}
