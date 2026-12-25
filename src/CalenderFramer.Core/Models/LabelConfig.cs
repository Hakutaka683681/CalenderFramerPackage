using CalenderFramer.Core.Layout;

namespace CalenderFramer.Core.Models;

public sealed class LabelConfig
{
    private string _holidayColor = "#DC2626";
    private string _sundayColor = "#DC2626";
    private string _saturdayColor = "#2563EB";
    private string _weekdayColor = "#1E293B";

    public WeekStart WeekStart { get; set; } = WeekStart.Sunday;
    public WeekdayFormat WeekdayFormat { get; set; } = WeekdayFormat.JaShort;
    public string[] CustomWeekdays { get; set; } = ["日", "月", "火", "水", "木", "金", "土"];
    public MonthFormat MonthFormat { get; set; } = MonthFormat.JaNum;
    public string[] CustomMonths { get; set; } = ["1月", "2月", "3月", "4月", "5月", "6月", "7月", "8月", "9月", "10月", "11月", "12月"];
    public bool ShowYearInHeader { get; set; } = true;
    public bool ShowHolidays { get; set; } = true;
    public bool ShowHolidayNames { get; set; } = true;
    public FontStyleId FontStyle { get; set; } = FontStyleId.Gothic;
    public double HeaderFontScale { get; set; } = 1.0;
    public double WeekdayFontScale { get; set; } = 1.0;
    public double DayFontScale { get; set; } = 1.0;
    public HorizontalTextAlign HeaderAlign { get; set; } = HorizontalTextAlign.Center;
    public HorizontalTextAlign DayAlign { get; set; } = HorizontalTextAlign.Center;

    public string HolidayColor
    {
        get => _holidayColor;
        set => _holidayColor = HexColor.Normalize(value, "#DC2626");
    }

    public string SundayColor
    {
        get => _sundayColor;
        set => _sundayColor = HexColor.Normalize(value, "#DC2626");
    }

    public string SaturdayColor
    {
        get => _saturdayColor;
        set => _saturdayColor = HexColor.Normalize(value, "#2563EB");
    }

    public string WeekdayColor
    {
        get => _weekdayColor;
        set => _weekdayColor = HexColor.Normalize(value, "#1E293B");
    }

    public LabelConfig Clone() => new()
    {
        WeekStart = WeekStart,
        WeekdayFormat = WeekdayFormat,
        CustomWeekdays = [.. CustomWeekdays],
        MonthFormat = MonthFormat,
        CustomMonths = [.. CustomMonths],
        ShowYearInHeader = ShowYearInHeader,
        ShowHolidays = ShowHolidays,
        ShowHolidayNames = ShowHolidayNames,
        FontStyle = FontStyle,
        HeaderFontScale = HeaderFontScale,
        WeekdayFontScale = WeekdayFontScale,
        DayFontScale = DayFontScale,
        HeaderAlign = HeaderAlign,
        DayAlign = DayAlign,
        HolidayColor = HolidayColor,
        SundayColor = SundayColor,
        SaturdayColor = SaturdayColor,
        WeekdayColor = WeekdayColor
    };
}
