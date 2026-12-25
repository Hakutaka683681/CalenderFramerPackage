using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Constants;

public static class BuiltinTemplates
{
    public static readonly IReadOnlyList<CalendarTemplateDefinition> All =
    [
        new(
            Id: "builtin-wall-modern",
            Name: "壁掛け A4 モダン",
            Description: "A4縦・300dpi・写真上56%・フチあり・ゴシック・白背景",
            IsBuiltin: true,
            Data: new CalendarTemplateData(
                Mode: CalendarMode.Mode1M,
                Canvas: new CanvasConfig
                {
                    PresetId = "a4",
                    WidthMm = 210,
                    HeightMm = 297,
                    Orientation = PaperOrientation.Portrait,
                    Dpi = 300,
                    DisplayUnit = DisplayUnit.Mm,
                    BackgroundColor = "#FFFFFF",
                    BleedMm = 0
                },
                Label: new LabelConfig
                {
                    WeekStart = WeekStart.Sunday,
                    WeekdayFormat = WeekdayFormat.JaShort,
                    MonthFormat = MonthFormat.JaNum,
                    ShowYearInHeader = true,
                    ShowHolidays = true,
                    ShowHolidayNames = true,
                    FontStyle = FontStyleId.Gothic,
                    HeaderFontScale = 1.0,
                    WeekdayFontScale = 1.0,
                    DayFontScale = 1.0,
                    HeaderAlign = HorizontalTextAlign.Center,
                    DayAlign = HorizontalTextAlign.Center,
                    HolidayColor = "#DC2626",
                    SundayColor = "#DC2626",
                    SaturdayColor = "#2563EB",
                    WeekdayColor = "#1E293B"
                },
                Layout: new LayoutConfig
                {
                    TemplateId = LayoutTemplateId.PhotoTop,
                    PhotoBorderless = false,
                    PhotoRatio = 0.56,
                    MarginMm = 10,
                    ShowSeparators = true,
                    PhotoRadiusMm = 0,
                    PhotoBorderWidthMm = 0,
                    PhotoBorderColor = "#CBD5E1",
                    CollagePreset = CollagePresetId.Single,
                    ShowPhotoCaption = false,
                    AutoCaptionFromExif = true,
                    CaptionAlign = HorizontalTextAlign.Left
                },
                Cover: new CoverConfig
                {
                    Enabled = false,
                    ShowYear = true,
                    YearText = string.Empty,
                    Title = "MY PHOTO CALENDAR",
                    Subtitle = string.Empty,
                    LayoutStyle = CoverLayoutStyle.PhotoTop,
                    TextColor = "#1E293B",
                    AccentColor = "#38BDF8"
                })),
        new(
            Id: "builtin-desk-cd",
            Name: "卓上 CD シンプル",
            Description: "卓上CD正方形 120mm・写真左52%・フチなし・丸ゴシック・クリーム背景",
            IsBuiltin: true,
            Data: new CalendarTemplateData(
                Mode: CalendarMode.Mode1M,
                Canvas: new CanvasConfig
                {
                    PresetId = "cd-square",
                    WidthMm = 120,
                    HeightMm = 120,
                    Orientation = PaperOrientation.Portrait,
                    Dpi = 300,
                    DisplayUnit = DisplayUnit.Mm,
                    BackgroundColor = "#FAF8F5",
                    BleedMm = 0
                },
                Label: new LabelConfig
                {
                    WeekStart = WeekStart.Sunday,
                    WeekdayFormat = WeekdayFormat.EnInitial,
                    MonthFormat = MonthFormat.NumPadded,
                    ShowYearInHeader = true,
                    ShowHolidays = true,
                    ShowHolidayNames = false,
                    FontStyle = FontStyleId.Rounded,
                    HeaderFontScale = 1.1,
                    WeekdayFontScale = 0.9,
                    DayFontScale = 1.0,
                    HeaderAlign = HorizontalTextAlign.Left,
                    DayAlign = HorizontalTextAlign.Center,
                    HolidayColor = "#E11D48",
                    SundayColor = "#E11D48",
                    SaturdayColor = "#0284C7",
                    WeekdayColor = "#334155"
                },
                Layout: new LayoutConfig
                {
                    TemplateId = LayoutTemplateId.PhotoLeft,
                    PhotoBorderless = true,
                    PhotoRatio = 0.52,
                    MarginMm = 6,
                    ShowSeparators = true,
                    PhotoRadiusMm = 0,
                    PhotoBorderWidthMm = 0.5,
                    PhotoBorderColor = "#CBD5E1",
                    CollagePreset = CollagePresetId.Single,
                    ShowPhotoCaption = false,
                    AutoCaptionFromExif = true,
                    CaptionAlign = HorizontalTextAlign.Left
                },
                Cover: new CoverConfig
                {
                    Enabled = false,
                    ShowYear = true,
                    YearText = string.Empty,
                    Title = "DESK CALENDAR",
                    Subtitle = string.Empty,
                    LayoutStyle = CoverLayoutStyle.FullBleedOverlay,
                    TextColor = "#1E293B",
                    AccentColor = "#38BDF8"
                })),
        new(
            Id: "builtin-postcard-wa",
            Name: "ハガキ 和風クラシック",
            Description: "ハガキ縦 100×148mm・350dpi・角丸4mm・枠線0.5mm・明朝・和風月名",
            IsBuiltin: true,
            Data: new CalendarTemplateData(
                Mode: CalendarMode.Mode1M,
                Canvas: new CanvasConfig
                {
                    PresetId = "postcard",
                    WidthMm = 100,
                    HeightMm = 148,
                    Orientation = PaperOrientation.Portrait,
                    Dpi = 350,
                    DisplayUnit = DisplayUnit.Mm,
                    BackgroundColor = "#FAF8F5",
                    BleedMm = 0
                },
                Label: new LabelConfig
                {
                    WeekStart = WeekStart.Sunday,
                    WeekdayFormat = WeekdayFormat.JaShort,
                    MonthFormat = MonthFormat.JaTraditional,
                    ShowYearInHeader = true,
                    ShowHolidays = true,
                    ShowHolidayNames = true,
                    FontStyle = FontStyleId.Mincho,
                    HeaderFontScale = 1.05,
                    WeekdayFontScale = 0.95,
                    DayFontScale = 1.0,
                    HeaderAlign = HorizontalTextAlign.Center,
                    DayAlign = HorizontalTextAlign.Center,
                    HolidayColor = "#B91C1C",
                    SundayColor = "#B91C1C",
                    SaturdayColor = "#1D4ED8",
                    WeekdayColor = "#1E293B"
                },
                Layout: new LayoutConfig
                {
                    TemplateId = LayoutTemplateId.PhotoTop,
                    PhotoBorderless = false,
                    PhotoRatio = 0.58,
                    MarginMm = 6,
                    ShowSeparators = true,
                    PhotoRadiusMm = 4,
                    PhotoBorderWidthMm = 0.5,
                    PhotoBorderColor = "#94A3B8",
                    CollagePreset = CollagePresetId.Single,
                    ShowPhotoCaption = false,
                    AutoCaptionFromExif = true,
                    CaptionAlign = HorizontalTextAlign.Left
                },
                Cover: new CoverConfig
                {
                    Enabled = false,
                    ShowYear = true,
                    YearText = string.Empty,
                    Title = "四季の暦",
                    Subtitle = string.Empty,
                    LayoutStyle = CoverLayoutStyle.PhotoTop,
                    TextColor = "#1E293B",
                    AccentColor = "#94A3B8"
                })),
        new(
            Id: "builtin-gallery-dark",
            Name: "A3 ギャラリー・ダーク",
            Description: "A3横 420×297mm・写真右60%・フチなし・欧文セリフ・濃紺背景・表紙ON",
            IsBuiltin: true,
            Data: new CalendarTemplateData(
                Mode: CalendarMode.Mode1M,
                Canvas: new CanvasConfig
                {
                    PresetId = "a3",
                    WidthMm = 420,
                    HeightMm = 297,
                    Orientation = PaperOrientation.Landscape,
                    Dpi = 300,
                    DisplayUnit = DisplayUnit.Mm,
                    BackgroundColor = "#0F172A",
                    BleedMm = 0
                },
                Label: new LabelConfig
                {
                    WeekStart = WeekStart.Monday,
                    WeekdayFormat = WeekdayFormat.EnShort,
                    MonthFormat = MonthFormat.EnShort,
                    ShowYearInHeader = true,
                    ShowHolidays = true,
                    ShowHolidayNames = true,
                    FontStyle = FontStyleId.Serif,
                    HeaderFontScale = 1.15,
                    WeekdayFontScale = 0.9,
                    DayFontScale = 1.0,
                    HeaderAlign = HorizontalTextAlign.Left,
                    DayAlign = HorizontalTextAlign.Right,
                    HolidayColor = "#F87171",
                    SundayColor = "#F87171",
                    SaturdayColor = "#60A5FA",
                    WeekdayColor = "#F8FAFC"
                },
                Layout: new LayoutConfig
                {
                    TemplateId = LayoutTemplateId.PhotoRight,
                    PhotoBorderless = true,
                    PhotoRatio = 0.60,
                    MarginMm = 14,
                    ShowSeparators = true,
                    PhotoRadiusMm = 0,
                    PhotoBorderWidthMm = 0,
                    PhotoBorderColor = "#334155",
                    CollagePreset = CollagePresetId.Single,
                    ShowPhotoCaption = false,
                    AutoCaptionFromExif = true,
                    CaptionAlign = HorizontalTextAlign.Left
                },
                Cover: new CoverConfig
                {
                    Enabled = true,
                    ShowYear = true,
                    YearText = string.Empty,
                    Title = "PHOTO EXHIBITION",
                    Subtitle = "Selected Works",
                    LayoutStyle = CoverLayoutStyle.FullBleedOverlay,
                    TextColor = "#F8FAFC",
                    AccentColor = "#38BDF8"
                }))
    ];
}
