namespace CalenderFramer.Core.Constants;

public static class AppConstants
{
    public const string AppName = "CalenderFramer";
    public const string AppVersion = "0.5";
    public const string CompatibleHtmlAppVersion = "2.0";
    public const int ProjectSchemaVersion = 2;
    public const int MaxCollageSlots = 4;

    public const int MaxCaptionLength = 80;
    public const int MaxCustomWeekdayLength = 10;
    public const int MaxCustomMonthLength = 20;
    public const int MaxTemplateNameLength = 40;
    public const int MaxCoverYearTextLength = 30;
    public const int MaxCoverTitleLength = 50;
    public const int MaxCoverSubtitleLength = 60;
    public const double FontScaleMin = 0.7;
    public const double FontScaleMax = 1.4;

    public const int YearSelectMin = 2025;
    public const int YearSelectMax = 2035;
    public const int SerializerYearMin = 1980;
    public const int SerializerYearMax = 2099;
    public const int ExifYearMin = 1970;
    public const int ExifYearMax = 2099;

    public const int MaxHistory = 30;
    public const int MaxCanvasDim = 16384;
    public const long MaxCanvasPixels = 100_000_000L;
    public const int HtmlMaxCanvasDim = 8192;
    public const long HtmlMaxCanvasPixels = 50_000_000L;
    public const int PreviewMaxEdgePx = 1600;

    public const double MinMm = 20.0;
    public const double MaxMm = 1000.0;

    public static readonly IReadOnlyList<int> DpiOptions = [150, 300, 350];

    public static readonly IReadOnlyList<string> BgSwatches =
    [
        "#FFFFFF",
        "#FAF8F5",
        "#F1F5F9",
        "#1E293B",
        "#0F172A"
    ];

    public static readonly IReadOnlyList<string> BorderColorSwatches =
    [
        "#FFFFFF",
        "#CBD5E1",
        "#94A3B8",
        "#334155",
        "#0F172A"
    ];
}
