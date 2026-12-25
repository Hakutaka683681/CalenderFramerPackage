using System.Collections.Concurrent;

namespace CalenderFramer.Core.Calendar;

/// <summary>
/// 日本の国民の祝日・振替休日・国民の休日（1980〜2099 年・現行法基準、2020/2021 五輪特例含む）を判定するエンジン。
/// </summary>
public static class HolidayEngine
{
    private static readonly ConcurrentDictionary<int, IReadOnlyDictionary<string, string>> Cache = new();

    public static string Pad2(int value) => value.ToString("D2");

    public static int GetNthWeekdayOfMonth(int year, int month1Based, DayOfWeek weekday, int nth)
    {
        var firstDow = new DateTime(year, month1Based, 1).DayOfWeek;
        var offset = ((int)weekday - (int)firstDow + 7) % 7;
        return 1 + offset + ((nth - 1) * 7);
    }

    /// <summary>春分の日（1980〜2099 年）。負数丸め誤差を避けるため浮動小数点 Floor を使用。</summary>
    public static int GetVernalEquinoxDay(int year)
    {
        return (int)Math.Floor(20.8431 + (0.242194 * (year - 1980)) - Math.Floor((year - 1980) / 4.0));
    }

    /// <summary>秋分の日（1980〜2099 年）。負数丸め誤差を避けるため浮動小数点 Floor を使用。</summary>
    public static int GetAutumnalEquinoxDay(int year)
    {
        return (int)Math.Floor(23.2488 + (0.242194 * (year - 1980)) - Math.Floor((year - 1980) / 4.0));
    }

    /// <summary>
    /// 指定年の祝日一覧（キー "MM-DD" → 祝日名）を返す。結果は年単位でスレッドセーフにキャッシュされる。
    /// </summary>
    public static IReadOnlyDictionary<string, string> GetHolidaysForYear(int year)
    {
        return Cache.GetOrAdd(year, BuildHolidaysForYear);
    }

    public static string GetHolidayName(int year, int month1Based, int day)
    {
        var map = GetHolidaysForYear(year);
        return map.TryGetValue(FormatKey(month1Based, day), out var name) ? name : string.Empty;
    }

    private static string FormatKey(int month1Based, int day) => $"{Pad2(month1Based)}-{Pad2(day)}";

    private static IReadOnlyDictionary<string, string> BuildHolidaysForYear(int year)
    {
        var baseHolidays = new Dictionary<string, string>(StringComparer.Ordinal);
        string Monday(int month, int nth) => Pad2(GetNthWeekdayOfMonth(year, month, DayOfWeek.Monday, nth));

        // 国民の祝日（固定・ハッピーマンデー・春分/秋分・五輪特例）
        baseHolidays["01-01"] = "元日";
        baseHolidays[$"01-{Monday(1, 2)}"] = "成人の日";
        baseHolidays["02-11"] = "建国記念の日";
        if (year >= 2020)
        {
            baseHolidays["02-23"] = "天皇誕生日";
        }

        baseHolidays[$"03-{Pad2(GetVernalEquinoxDay(year))}"] = "春分の日";
        baseHolidays["04-29"] = "昭和の日";
        baseHolidays["05-03"] = "憲法記念日";
        baseHolidays["05-04"] = "みどりの日";
        baseHolidays["05-05"] = "こどもの日";

        if (year == 2020)
        {
            baseHolidays["07-23"] = "海の日";
            baseHolidays["07-24"] = "スポーツの日";
            baseHolidays["08-10"] = "山の日";
        }
        else if (year == 2021)
        {
            baseHolidays["07-22"] = "海の日";
            baseHolidays["07-23"] = "スポーツの日";
            baseHolidays["08-08"] = "山の日";
        }
        else
        {
            baseHolidays[$"07-{Monday(7, 3)}"] = "海の日";
            baseHolidays["08-11"] = "山の日";
            baseHolidays[$"10-{Monday(10, 2)}"] = "スポーツの日";
        }

        baseHolidays[$"09-{Monday(9, 3)}"] = "敬老の日";
        baseHolidays[$"09-{Pad2(GetAutumnalEquinoxDay(year))}"] = "秋分の日";
        baseHolidays["11-03"] = "文化の日";
        baseHolidays["11-23"] = "勤労感謝の日";

        var all = new Dictionary<string, string>(baseHolidays, StringComparer.Ordinal);

        // 国民の休日（前日・翌日が同一年に属し、共に「国民の祝日」に挟まれた日曜以外の平日）
        for (var m = 1; m <= 12; m++)
        {
            var daysInMonth = DateTime.DaysInMonth(year, m);
            for (var d = 1; d <= daysInMonth; d++)
            {
                var key = FormatKey(m, d);
                if (baseHolidays.ContainsKey(key))
                {
                    continue;
                }

                var dt = new DateTime(year, m, d);
                if (dt.DayOfWeek == DayOfWeek.Sunday)
                {
                    continue;
                }

                var prev = dt.AddDays(-1);
                var next = dt.AddDays(1);
                if (prev.Year == year
                    && next.Year == year
                    && baseHolidays.ContainsKey(FormatKey(prev.Month, prev.Day))
                    && baseHolidays.ContainsKey(FormatKey(next.Month, next.Day)))
                {
                    all[key] = "国民の休日";
                }
            }
        }

        // 振替休日（基本祝日が日曜日のとき、同一年内で最大 7 日先の最初の非基本祝日を休日化）
        foreach (var key in baseHolidays.Keys)
        {
            var m = int.Parse(key.AsSpan(0, 2));
            var d = int.Parse(key.AsSpan(3, 2));
            var dt = new DateTime(year, m, d);
            if (dt.DayOfWeek != DayOfWeek.Sunday)
            {
                continue;
            }

            for (var offset = 1; offset <= 7; offset++)
            {
                var next = dt.AddDays(offset);
                if (next.Year != year)
                {
                    break;
                }

                var nextKey = FormatKey(next.Month, next.Day);
                if (!baseHolidays.ContainsKey(nextKey))
                {
                    if (!all.ContainsKey(nextKey))
                    {
                        all[nextKey] = "振替休日";
                    }

                    break;
                }
            }
        }

        return all;
    }
}
