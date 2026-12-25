namespace CalenderFramer.Core.Models;

public sealed record CalendarBlockGeometry(
    int Month,
    double X,
    double Y,
    double W,
    double H,
    double HeaderCenterX,
    double HeaderCenterY,
    double HeaderFontSizeMm,
    double SeparatorY,
    double WeekdayCenterY,
    double WeekdayFontSizeMm,
    double GridX,
    double GridY,
    double GridW,
    double GridH,
    double ColW,
    double RowH,
    double DayFontSizeMm,
    double HolidayFontSizeMm,
    bool CanShowHolidayName);
