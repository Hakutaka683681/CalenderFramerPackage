using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Serialization;

/// <summary>
/// HTML v2.0 双方向互換の設定 JSON（schemaVersion: 2）外枠エンベロープ DTO。
/// </summary>
public sealed class SettingsEnvelope
{
    public string App { get; set; } = AppConstants.AppName;
    public int SchemaVersion { get; set; } = AppConstants.ProjectSchemaVersion;
    public string AppVersion { get; set; } = AppConstants.AppVersion;
    public string Kind { get; set; } = "settings";
    public string ExportedAt { get; set; } = string.Empty;
    public SettingsDataPayload Data { get; set; } = new();

    public static SettingsEnvelope FromState(CalendarState state, DateTimeOffset? exportedAtUtc = null)
    {
        var cover = state.Cover ?? new CoverConfig();
        return new SettingsEnvelope
        {
            App = AppConstants.AppName,
            SchemaVersion = AppConstants.ProjectSchemaVersion,
            AppVersion = AppConstants.AppVersion,
            Kind = "settings",
            ExportedAt = (exportedAtUtc ?? DateTimeOffset.UtcNow).UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
            Data = new SettingsDataPayload
            {
                Year = state.Year,
                StartMonth = Math.Clamp(state.StartMonth, 1, 12),
                Mode = state.Mode.ToWireString(),
                Canvas = new CanvasPayload
                {
                    PresetId = state.Canvas.PresetId,
                    WidthMm = state.Canvas.WidthMm,
                    HeightMm = state.Canvas.HeightMm,
                    Orientation = state.Canvas.Orientation.ToWireString(),
                    Dpi = state.Canvas.Dpi,
                    DisplayUnit = state.Canvas.DisplayUnit.ToWireString(),
                    BackgroundColor = HexColor.Normalize(state.Canvas.BackgroundColor, "#FFFFFF"),
                    BleedMm = state.Canvas.BleedMm
                },
                Label = new LabelPayload
                {
                    WeekStart = state.Label.WeekStart.ToWireString(),
                    WeekdayFormat = state.Label.WeekdayFormat.ToWireString(),
                    CustomWeekdays = [.. state.Label.CustomWeekdays],
                    MonthFormat = state.Label.MonthFormat.ToWireString(),
                    CustomMonths = [.. state.Label.CustomMonths],
                    ShowYearInHeader = state.Label.ShowYearInHeader,
                    ShowHolidays = state.Label.ShowHolidays,
                    ShowHolidayNames = state.Label.ShowHolidayNames,
                    FontStyle = state.Label.FontStyle.ToWireString(),
                    HeaderFontScale = state.Label.HeaderFontScale,
                    WeekdayFontScale = state.Label.WeekdayFontScale,
                    DayFontScale = state.Label.DayFontScale,
                    HeaderAlign = state.Label.HeaderAlign.ToWireString(),
                    DayAlign = state.Label.DayAlign.ToWireString(),
                    HolidayColor = HexColor.Normalize(state.Label.HolidayColor, "#DC2626"),
                    SundayColor = HexColor.Normalize(state.Label.SundayColor, "#DC2626"),
                    SaturdayColor = HexColor.Normalize(state.Label.SaturdayColor, "#2563EB"),
                    WeekdayColor = HexColor.Normalize(state.Label.WeekdayColor, "#1E293B")
                },
                Layout = new LayoutPayload
                {
                    TemplateId = state.Layout.TemplateId.ToWireString(),
                    PhotoBorderless = state.Layout.PhotoBorderless,
                    PhotoRatio = state.Layout.PhotoRatio,
                    MarginMm = state.Layout.MarginMm,
                    ShowSeparators = state.Layout.ShowSeparators,
                    PhotoRadiusMm = state.Layout.PhotoRadiusMm,
                    PhotoBorderWidthMm = state.Layout.PhotoBorderWidthMm,
                    PhotoBorderColor = HexColor.Normalize(state.Layout.PhotoBorderColor, "#CBD5E1"),
                    CollagePreset = state.Layout.CollagePreset.ToWireString(),
                    ShowPhotoCaption = state.Layout.ShowPhotoCaption,
                    AutoCaptionFromExif = state.Layout.AutoCaptionFromExif,
                    CaptionAlign = state.Layout.CaptionAlign.ToWireString()
                },
                Cover = new CoverPayload
                {
                    Enabled = cover.Enabled,
                    ShowYear = cover.ShowYear,
                    YearText = cover.YearText ?? string.Empty,
                    Title = cover.Title ?? string.Empty,
                    Subtitle = cover.Subtitle ?? string.Empty,
                    LayoutStyle = cover.LayoutStyle.ToWireString(),
                    TextColor = HexColor.Normalize(cover.TextColor, "#1E293B"),
                    AccentColor = HexColor.Normalize(cover.AccentColor, "#38BDF8")
                }
            }
        };
    }

    public sealed class SettingsDataPayload
    {
        public int Year { get; set; }
        public int StartMonth { get; set; }
        public string Mode { get; set; } = "1m";
        public CanvasPayload Canvas { get; set; } = new();
        public LabelPayload Label { get; set; } = new();
        public LayoutPayload Layout { get; set; } = new();
        public CoverPayload Cover { get; set; } = new();
    }

    public sealed class CanvasPayload
    {
        public string PresetId { get; set; } = "a4";
        public double WidthMm { get; set; } = 210.0;
        public double HeightMm { get; set; } = 297.0;
        public string Orientation { get; set; } = "portrait";
        public int Dpi { get; set; } = 300;
        public string DisplayUnit { get; set; } = "mm";
        public string BackgroundColor { get; set; } = "#FFFFFF";
        public double BleedMm { get; set; } = 0.0;
    }

    public sealed class LabelPayload
    {
        public string WeekStart { get; set; } = "sunday";
        public string WeekdayFormat { get; set; } = "ja-short";
        public string[] CustomWeekdays { get; set; } = ["日", "月", "火", "水", "木", "金", "土"];
        public string MonthFormat { get; set; } = "ja-num";
        public string[] CustomMonths { get; set; } = ["1月", "2月", "3月", "4月", "5月", "6月", "7月", "8月", "9月", "10月", "11月", "12月"];
        public bool ShowYearInHeader { get; set; } = true;
        public bool ShowHolidays { get; set; } = true;
        public bool ShowHolidayNames { get; set; } = true;
        public string FontStyle { get; set; } = "gothic";
        public double HeaderFontScale { get; set; } = 1.0;
        public double WeekdayFontScale { get; set; } = 1.0;
        public double DayFontScale { get; set; } = 1.0;
        public string HeaderAlign { get; set; } = "center";
        public string DayAlign { get; set; } = "center";
        public string HolidayColor { get; set; } = "#DC2626";
        public string SundayColor { get; set; } = "#DC2626";
        public string SaturdayColor { get; set; } = "#2563EB";
        public string WeekdayColor { get; set; } = "#1E293B";
    }

    public sealed class LayoutPayload
    {
        public string TemplateId { get; set; } = "photo-top";
        public bool PhotoBorderless { get; set; } = false;
        public double PhotoRatio { get; set; } = 0.56;
        public double MarginMm { get; set; } = 10.0;
        public bool ShowSeparators { get; set; } = true;
        public double PhotoRadiusMm { get; set; } = 0.0;
        public double PhotoBorderWidthMm { get; set; } = 0.0;
        public string PhotoBorderColor { get; set; } = "#CBD5E1";
        public string CollagePreset { get; set; } = "single";
        public bool ShowPhotoCaption { get; set; } = false;
        public bool AutoCaptionFromExif { get; set; } = true;
        public string CaptionAlign { get; set; } = "left";
    }

    public sealed class CoverPayload
    {
        public bool Enabled { get; set; } = false;
        public bool ShowYear { get; set; } = true;
        public string YearText { get; set; } = string.Empty;
        public string Title { get; set; } = "MY PHOTO CALENDAR";
        public string Subtitle { get; set; } = string.Empty;
        public string LayoutStyle { get; set; } = "photo-top";
        public string TextColor { get; set; } = "#1E293B";
        public string AccentColor { get; set; } = "#38BDF8";
    }
}
