using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Calendar;

/// <summary>
/// 曜日・月見出し・シート短縮タイトル・文字幅フィット計算を担当するフォーマッタ。
/// </summary>
public static class LabelFormatter
{
    public static string[] GetWeekdayLabels(LabelConfig labelConfig)
    {
        var jaShortFallback = LabelPresets.WeekdayPresets[WeekdayFormat.JaShort];
        string[] baseLabels;

        if (labelConfig.WeekdayFormat == WeekdayFormat.Custom)
        {
            baseLabels = new string[7];
            for (var i = 0; i < 7; i++)
            {
                var raw = labelConfig.CustomWeekdays is not null && i < labelConfig.CustomWeekdays.Length
                    ? labelConfig.CustomWeekdays[i]
                    : null;
                var trimmed = raw?.Trim() ?? string.Empty;
                baseLabels[i] = trimmed.Length > 0 ? trimmed : jaShortFallback[i];
            }
        }
        else
        {
            var preset = LabelPresets.WeekdayPresets.TryGetValue(labelConfig.WeekdayFormat, out var found)
                ? found
                : jaShortFallback;
            baseLabels = preset.ToArray();
        }

        if (labelConfig.WeekStart == WeekStart.Monday)
        {
            return [baseLabels[1], baseLabels[2], baseLabels[3], baseLabels[4], baseLabels[5], baseLabels[6], baseLabels[0]];
        }

        return baseLabels;
    }

    public static string GetMonthLabel(int month1Based, LabelConfig labelConfig, int year)
    {
        var idx = Math.Clamp(month1Based - 1, 0, 11);
        var jaNumFallback = LabelPresets.MonthPresets[MonthFormat.JaNum];
        string monthText;

        if (labelConfig.MonthFormat == MonthFormat.Custom)
        {
            var raw = labelConfig.CustomMonths is not null && idx < labelConfig.CustomMonths.Length
                ? labelConfig.CustomMonths[idx]
                : null;
            var trimmed = raw?.Trim() ?? string.Empty;
            monthText = trimmed.Length > 0 ? trimmed : jaNumFallback[idx];
        }
        else
        {
            var list = LabelPresets.MonthPresets.TryGetValue(labelConfig.MonthFormat, out var found)
                ? found
                : jaNumFallback;
            monthText = list[idx];
        }

        return labelConfig.ShowYearInHeader ? $"{year}  {monthText}" : monthText;
    }

    public static string GetSheetShortTitle(
        IReadOnlyList<int> months,
        LabelConfig labelConfig,
        int? baseYear = null,
        int startMonth = 1)
    {
        if (months.Count == 0)
        {
            return string.Empty;
        }

        var sm = Math.Clamp(startMonth, 1, 12);

        string FormatOne(int month)
        {
            var effYear = baseYear.HasValue ? CalendarGenerator.GetEffectiveYear(baseYear.Value, month, sm) : (int?)null;
            var showRolledYear = sm > 1 && baseYear.HasValue && effYear != baseYear.Value;
            var cfg = labelConfig.Clone();
            cfg.ShowYearInHeader = showRolledYear;
            return GetMonthLabel(month, cfg, effYear ?? 0);
        }

        if (months.Count == 1)
        {
            return FormatOne(months[0]);
        }

        var first = FormatOne(months[0]);
        var last = FormatOne(months[^1]);
        return $"{first} \u301C {last}";
    }

    public static string GetFontStack(LabelConfig? labelConfig)
    {
        var style = labelConfig?.FontStyle ?? FontStyleId.Gothic;
        return FontStylePresets.GetById(style).CssStack;
    }

    public static double FitFontSizeToWidth(
        string? text,
        double maxWidthMm,
        double baseFontSizeMm,
        double minSizeMm = 1.4,
        FontStyleId fontStyle = FontStyleId.Gothic,
        int fontWeight = 600,
        ITextMeasurer? measurer = null)
    {
        if (string.IsNullOrEmpty(text) || maxWidthMm <= 0)
        {
            return baseFontSizeMm;
        }

        var activeMeasurer = measurer ?? FallbackTextMeasurer.Instance;
        var emRatio = activeMeasurer.MeasureEmRatio(text, fontStyle, fontWeight);
        var estWidth = emRatio * baseFontSizeMm;
        var limit = maxWidthMm * 0.92;
        if (estWidth <= limit || estWidth <= 0)
        {
            return baseFontSizeMm;
        }

        return Math.Max(minSizeMm, baseFontSizeMm * (limit / estWidth));
    }
}
