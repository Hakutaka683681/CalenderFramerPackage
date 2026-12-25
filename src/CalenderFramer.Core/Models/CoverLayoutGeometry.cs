namespace CalenderFramer.Core.Models;

public sealed record CoverLayoutGeometry(
    CoverLayoutStyle Style,
    RectMm PhotoFrame,
    PhotoFrameStyle PhotoStyle,
    RectMm TextArea,
    CoverOverlayBandModel? OverlayBand,
    string FontStack,
    FontStyleId FontStyle,
    string AccentColor,
    string TextColor,
    string SubtitleColor,
    double CenterXMm,
    double MaxTextWMm,
    CoverTextLineModel? Year,
    CoverAccentLineModel? AccentLine,
    CoverTextLineModel? Title,
    CoverTextLineModel? Subtitle);
