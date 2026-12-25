using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Constants;

public static class LabelPresets
{
    public static readonly IReadOnlyDictionary<WeekdayFormat, IReadOnlyList<string>> WeekdayPresets =
        new Dictionary<WeekdayFormat, IReadOnlyList<string>>
        {
            [WeekdayFormat.JaShort] = ["日", "月", "火", "水", "木", "金", "土"],
            [WeekdayFormat.EnShort] = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"],
            [WeekdayFormat.EnUpper] = ["SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT"],
            [WeekdayFormat.EnInitial] = ["S", "M", "T", "W", "T", "F", "S"],
            [WeekdayFormat.JaFull] = ["日曜日", "月曜日", "火曜日", "水曜日", "木曜日", "金曜日", "土曜日"],
            [WeekdayFormat.EnFull] = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"]
        };

    public static readonly IReadOnlyDictionary<MonthFormat, IReadOnlyList<string>> MonthPresets =
        new Dictionary<MonthFormat, IReadOnlyList<string>>
        {
            [MonthFormat.JaNum] = ["1月", "2月", "3月", "4月", "5月", "6月", "7月", "8月", "9月", "10月", "11月", "12月"],
            [MonthFormat.Num] = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "11", "12"],
            [MonthFormat.NumPadded] = ["01", "02", "03", "04", "05", "06", "07", "08", "09", "10", "11", "12"],
            [MonthFormat.EnShort] = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"],
            [MonthFormat.EnUpper] = ["JAN", "FEB", "MAR", "APR", "MAY", "JUN", "JUL", "AUG", "SEP", "OCT", "NOV", "DEC"],
            [MonthFormat.EnFull] = ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"],
            [MonthFormat.JaTraditional] = ["睦月", "如月", "弥生", "卯月", "皐月", "水無月", "文月", "葉月", "長月", "神無月", "霜月", "師走"]
        };

    public static readonly IReadOnlyDictionary<CalendarMode, ModeSpec> ModeSpecs =
        new Dictionary<CalendarMode, ModeSpec>
        {
            [CalendarMode.Mode1M] = new(CalendarMode.Mode1M, "1ヶ月×12枚", 12, 1),
            [CalendarMode.Mode2M] = new(CalendarMode.Mode2M, "2ヶ月×6枚", 6, 2),
            [CalendarMode.Mode3M] = new(CalendarMode.Mode3M, "3ヶ月×4枚", 4, 3)
        };

    public static readonly IReadOnlyList<LayoutTemplateInfo> LayoutTemplates =
    [
        new(LayoutTemplateId.PhotoTop, "写真上・カレンダー下"),
        new(LayoutTemplateId.PhotoBottom, "写真下・カレンダー上"),
        new(LayoutTemplateId.PhotoRight, "カレンダー左・写真右"),
        new(LayoutTemplateId.PhotoLeft, "写真左・カレンダー右")
    ];
}
