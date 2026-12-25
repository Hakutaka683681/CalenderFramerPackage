using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Serialization;

/// <summary>
/// 正規化済みの設定データ一式（写真ID・割当は含まない）。
/// </summary>
public sealed record NormalizedSettingsData(
    int Year,
    int StartMonth,
    CalendarMode Mode,
    CanvasConfig Canvas,
    LabelConfig Label,
    LayoutConfig Layout,
    CoverConfig Cover)
{
    public CalendarTemplateData ToTemplateData() => new(
        Mode,
        Canvas.Clone(),
        Label.Clone(),
        Layout.Clone(),
        Cover.Clone());
}
