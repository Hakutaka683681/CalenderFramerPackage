namespace CalenderFramer.Core.Models;

public readonly record struct CalendarDayCell(
    int? Date,
    int DayOfWeek,
    bool IsWeekend,
    bool IsHoliday,
    string HolidayName);
