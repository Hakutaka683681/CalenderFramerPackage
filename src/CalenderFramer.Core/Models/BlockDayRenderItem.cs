namespace CalenderFramer.Core.Models;

public sealed record BlockDayRenderItem(
    int Col,
    int Row,
    int Date,
    string Text,
    double XMm,
    double YMm,
    double FontSizeMm,
    string Color,
    bool IsHoliday,
    bool ShowHolidayName,
    string HolidayName,
    double HolidayYMm,
    double HolidayBaseFontSizeMm,
    double HolidayMaxWidthMm);
