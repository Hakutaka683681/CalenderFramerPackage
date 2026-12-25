namespace CalenderFramer.Core.Models;

public sealed record CalendarBlockRenderModel(
    string FontStack,
    FontStyleId FontStyle,
    int EffectiveYear,
    HorizontalTextAlign HeaderAlign,
    HorizontalTextAlign DayAlign,
    string HeaderAnchor,
    string DayAnchor,
    BlockHeaderRenderItem Header,
    BlockSeparatorRenderItem? Separator,
    IReadOnlyList<BlockWeekdayRenderItem> Weekdays,
    IReadOnlyList<BlockDayRenderItem> Days);
