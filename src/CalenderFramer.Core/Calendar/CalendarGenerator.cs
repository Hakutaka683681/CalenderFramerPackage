using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Calendar;

/// <summary>
/// 固定 6 週 × 7 列（42 セル）のカレンダーグリッド生成および年またぎ実効年・シート割当月計算を行う。
/// </summary>
public static class CalendarGenerator
{
    public const int FixedGridCellCount = 42;

    public static int GetDaysInMonth(int year, int month1Based) => DateTime.DaysInMonth(year, month1Based);

    /// <summary>
    /// 指定年月の日付セル 42 個（6 週 × 7 列）を返す。
    /// </summary>
    public static CalendarDayCell[] GenerateMonthGrid(
        int year,
        int month1Based,
        WeekStart weekStart,
        bool includeHolidays = true)
    {
        var firstDow = (int)new DateTime(year, month1Based, 1).DayOfWeek; // 0=日..6=土
        var daysInMonth = GetDaysInMonth(year, month1Based);
        var offset = weekStart == WeekStart.Monday ? (firstDow + 6) % 7 : firstDow;
        var cells = new CalendarDayCell[FixedGridCellCount];

        for (var i = 0; i < FixedGridCellCount; i++)
        {
            var dayNum = i - offset + 1;
            var colDow = weekStart == WeekStart.Monday ? ((i % 7) + 1) % 7 : i % 7;
            var isWeekend = colDow is 0 or 6;

            if (dayNum >= 1 && dayNum <= daysInMonth)
            {
                var hName = includeHolidays ? HolidayEngine.GetHolidayName(year, month1Based, dayNum) : string.Empty;
                cells[i] = new CalendarDayCell(
                    Date: dayNum,
                    DayOfWeek: colDow,
                    IsWeekend: isWeekend,
                    IsHoliday: hName.Length > 0,
                    HolidayName: hName);
            }
            else
            {
                cells[i] = new CalendarDayCell(
                    Date: null,
                    DayOfWeek: colDow,
                    IsWeekend: isWeekend,
                    IsHoliday: false,
                    HolidayName: string.Empty);
            }
        }

        return cells;
    }

    /// <summary>
    /// 任意開始月における対象月の実効年を返す（例: 2027 年 4 月始まり時の 1〜3 月 → 2028）。
    /// </summary>
    public static int GetEffectiveYear(int baseYear, int month1Based, int startMonth = 1)
    {
        var sm = Math.Clamp(startMonth, 1, 12);
        return month1Based < sm ? baseYear + 1 : baseYear;
    }

    /// <summary>
    /// 期間表記文字列を返す（1 月始まり="2027"、4 月始まり="2027 - 2028"）。
    /// </summary>
    public static string GetPeriodLabel(int baseYear, int startMonth = 1)
    {
        var sm = Math.Clamp(startMonth, 1, 12);
        return sm == 1 ? baseYear.ToString() : $"{baseYear} - {baseYear + 1}";
    }

    public static int[] GetMonthsForSheet(CalendarMode mode, int sheetIndex, int startMonth = 1)
    {
        var sm = Math.Clamp(startMonth, 1, 12);
        var count = LabelPresets.ModeSpecs[mode].MonthsPerSheet;
        var months = new int[count];
        for (var i = 0; i < count; i++)
        {
            months[i] = ((sm - 1 + (sheetIndex * count) + i) % 12) + 1;
        }

        return months;
    }

    public static CalendarSheet[] BuildSheetsForMode(
        CalendarMode mode,
        IReadOnlyList<SheetAssignment>? assignments = null,
        int startMonth = 1)
    {
        var count = LabelPresets.ModeSpecs[mode].SheetCount;
        var modeWire = mode.ToWireString();
        var sheets = new CalendarSheet[count];

        for (var i = 0; i < count; i++)
        {
            var assignment = assignments is not null && i < assignments.Count
                ? assignments[i].Clone()
                : SheetAssignment.CreateEmpty();
            sheets[i] = new CalendarSheet(
                id: $"{modeWire}-{i}",
                sheetIndex: i,
                months: GetMonthsForSheet(mode, i, startMonth),
                slots: assignment.Slots,
                caption: assignment.Caption);
        }

        return sheets;
    }
}
