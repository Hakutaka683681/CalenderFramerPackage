namespace CalenderFramer.Core.Models;

/// <summary>
/// HTML v2.0 JSON スキーマ識別子と C# 列挙型の双方向変換を提供する拡張メソッド群。
/// </summary>
public static class EnumWireExtensions
{
    public static string ToWireString(this CalendarMode value) => value switch
    {
        CalendarMode.Mode1M => "1m",
        CalendarMode.Mode2M => "2m",
        CalendarMode.Mode3M => "3m",
        _ => "1m"
    };

    public static CalendarMode ParseCalendarMode(string? value, CalendarMode fallback = CalendarMode.Mode1M) => value switch
    {
        "1m" => CalendarMode.Mode1M,
        "2m" => CalendarMode.Mode2M,
        "3m" => CalendarMode.Mode3M,
        _ => fallback
    };

    public static string ToWireString(this EditingTarget value) => value switch
    {
        EditingTarget.Cover => "cover",
        _ => "sheet"
    };

    public static EditingTarget ParseEditingTarget(string? value, EditingTarget fallback = EditingTarget.Sheet) => value switch
    {
        "cover" => EditingTarget.Cover,
        "sheet" => EditingTarget.Sheet,
        _ => fallback
    };

    public static string ToWireString(this InspectorTab value) => value switch
    {
        InspectorTab.Photo => "photo",
        InspectorTab.Label => "label",
        InspectorTab.Layout => "layout",
        _ => "canvas"
    };

    public static InspectorTab ParseInspectorTab(string? value, InspectorTab fallback = InspectorTab.Canvas) => value switch
    {
        "canvas" => InspectorTab.Canvas,
        "photo" => InspectorTab.Photo,
        "label" => InspectorTab.Label,
        "layout" => InspectorTab.Layout,
        _ => fallback
    };

    public static string ToWireString(this PaperOrientation value) => value switch
    {
        PaperOrientation.Landscape => "landscape",
        _ => "portrait"
    };

    public static PaperOrientation ParsePaperOrientation(string? value, PaperOrientation fallback = PaperOrientation.Portrait) => value switch
    {
        "landscape" => PaperOrientation.Landscape,
        "portrait" => PaperOrientation.Portrait,
        _ => fallback
    };

    public static string ToWireString(this DisplayUnit value) => value switch
    {
        DisplayUnit.Px => "px",
        _ => "mm"
    };

    public static DisplayUnit ParseDisplayUnit(string? value, DisplayUnit fallback = DisplayUnit.Mm) => value switch
    {
        "px" => DisplayUnit.Px,
        "mm" => DisplayUnit.Mm,
        _ => fallback
    };

    public static string ToWireString(this WeekStart value) => value switch
    {
        WeekStart.Monday => "monday",
        _ => "sunday"
    };

    public static WeekStart ParseWeekStart(string? value, WeekStart fallback = WeekStart.Sunday) => value switch
    {
        "monday" => WeekStart.Monday,
        "sunday" => WeekStart.Sunday,
        _ => fallback
    };

    public static string ToWireString(this WeekdayFormat value) => value switch
    {
        WeekdayFormat.JaShort => "ja-short",
        WeekdayFormat.EnShort => "en-short",
        WeekdayFormat.EnUpper => "en-upper",
        WeekdayFormat.EnInitial => "en-initial",
        WeekdayFormat.JaFull => "ja-full",
        WeekdayFormat.EnFull => "en-full",
        WeekdayFormat.Custom => "custom",
        _ => "ja-short"
    };

    public static WeekdayFormat ParseWeekdayFormat(string? value, WeekdayFormat fallback = WeekdayFormat.JaShort) => value switch
    {
        "ja-short" => WeekdayFormat.JaShort,
        "en-short" => WeekdayFormat.EnShort,
        "en-upper" => WeekdayFormat.EnUpper,
        "en-initial" => WeekdayFormat.EnInitial,
        "ja-full" => WeekdayFormat.JaFull,
        "en-full" => WeekdayFormat.EnFull,
        "custom" => WeekdayFormat.Custom,
        _ => fallback
    };

    public static string ToWireString(this MonthFormat value) => value switch
    {
        MonthFormat.JaNum => "ja-num",
        MonthFormat.Num => "num",
        MonthFormat.NumPadded => "num-padded",
        MonthFormat.EnShort => "en-short",
        MonthFormat.EnUpper => "en-upper",
        MonthFormat.EnFull => "en-full",
        MonthFormat.JaTraditional => "ja-traditional",
        MonthFormat.Custom => "custom",
        _ => "ja-num"
    };

    public static MonthFormat ParseMonthFormat(string? value, MonthFormat fallback = MonthFormat.JaNum) => value switch
    {
        "ja-num" => MonthFormat.JaNum,
        "num" => MonthFormat.Num,
        "num-padded" => MonthFormat.NumPadded,
        "en-short" => MonthFormat.EnShort,
        "en-upper" => MonthFormat.EnUpper,
        "en-full" => MonthFormat.EnFull,
        "ja-traditional" => MonthFormat.JaTraditional,
        "custom" => MonthFormat.Custom,
        _ => fallback
    };

    public static string ToWireString(this FontStyleId value) => value switch
    {
        FontStyleId.Mincho => "mincho",
        FontStyleId.Rounded => "rounded",
        FontStyleId.Serif => "serif",
        FontStyleId.Mono => "mono",
        _ => "gothic"
    };

    public static FontStyleId ParseFontStyleId(string? value, FontStyleId fallback = FontStyleId.Gothic) => value switch
    {
        "gothic" => FontStyleId.Gothic,
        "mincho" => FontStyleId.Mincho,
        "rounded" => FontStyleId.Rounded,
        "serif" => FontStyleId.Serif,
        "mono" => FontStyleId.Mono,
        _ => fallback
    };

    public static string ToWireString(this HorizontalTextAlign value) => value switch
    {
        HorizontalTextAlign.Left => "left",
        HorizontalTextAlign.Right => "right",
        _ => "center"
    };

    public static HorizontalTextAlign ParseHorizontalTextAlign(string? value, HorizontalTextAlign fallback = HorizontalTextAlign.Center) => value switch
    {
        "left" => HorizontalTextAlign.Left,
        "center" => HorizontalTextAlign.Center,
        "right" => HorizontalTextAlign.Right,
        _ => fallback
    };

    public static string ToWireString(this LayoutTemplateId value) => value switch
    {
        LayoutTemplateId.PhotoBottom => "photo-bottom",
        LayoutTemplateId.PhotoRight => "photo-right",
        LayoutTemplateId.PhotoLeft => "photo-left",
        _ => "photo-top"
    };

    public static LayoutTemplateId ParseLayoutTemplateId(string? value, LayoutTemplateId fallback = LayoutTemplateId.PhotoTop) => value switch
    {
        "photo-top" => LayoutTemplateId.PhotoTop,
        "photo-bottom" => LayoutTemplateId.PhotoBottom,
        "photo-right" => LayoutTemplateId.PhotoRight,
        "photo-left" => LayoutTemplateId.PhotoLeft,
        _ => fallback
    };

    public static string ToWireString(this CollagePresetId value) => value switch
    {
        CollagePresetId.Grid2H => "grid-2h",
        CollagePresetId.Grid2V => "grid-2v",
        CollagePresetId.Grid3 => "grid-3",
        CollagePresetId.Grid4 => "grid-4",
        _ => "single"
    };

    public static CollagePresetId ParseCollagePresetId(string? value, CollagePresetId fallback = CollagePresetId.Single) => value switch
    {
        "single" => CollagePresetId.Single,
        "grid-2h" => CollagePresetId.Grid2H,
        "grid-2v" => CollagePresetId.Grid2V,
        "grid-3" => CollagePresetId.Grid3,
        "grid-4" => CollagePresetId.Grid4,
        _ => fallback
    };

    public static string ToWireString(this CoverLayoutStyle value) => value switch
    {
        CoverLayoutStyle.PhotoBottom => "photo-bottom",
        CoverLayoutStyle.FullBleedOverlay => "full-bleed-overlay",
        _ => "photo-top"
    };

    public static CoverLayoutStyle ParseCoverLayoutStyle(string? value, CoverLayoutStyle fallback = CoverLayoutStyle.PhotoTop) => value switch
    {
        "photo-top" => CoverLayoutStyle.PhotoTop,
        "photo-bottom" => CoverLayoutStyle.PhotoBottom,
        "full-bleed-overlay" => CoverLayoutStyle.FullBleedOverlay,
        _ => fallback
    };

    public static string ToWireString(this PhotoFitMode value) => value switch
    {
        PhotoFitMode.Contain => "contain",
        _ => "cover"
    };

    public static PhotoFitMode ParsePhotoFitMode(string? value, PhotoFitMode fallback = PhotoFitMode.Cover) => value switch
    {
        "contain" => PhotoFitMode.Contain,
        "cover" => PhotoFitMode.Cover,
        _ => fallback
    };

    public static string ToWireString(this DpiStatusLevel value) => value switch
    {
        DpiStatusLevel.Warn => "warn",
        DpiStatusLevel.Danger => "danger",
        _ => "ok"
    };

    public static string ToWireString(this QualityIssueCode value) => value switch
    {
        QualityIssueCode.NoPhoto => "no-photo",
        QualityIssueCode.LowDpiWarn => "low-dpi-warn",
        QualityIssueCode.LowDpiDanger => "low-dpi-danger",
        _ => "ok"
    };

    public static string ToWireString(this ExportFormat value) => value switch
    {
        ExportFormat.Jpg => "jpg",
        ExportFormat.Png => "png",
        _ => "pdf"
    };

    public static ExportFormat ParseExportFormat(string? value, ExportFormat fallback = ExportFormat.Pdf) => value switch
    {
        "jpg" => ExportFormat.Jpg,
        "png" => ExportFormat.Png,
        "pdf" => ExportFormat.Pdf,
        _ => fallback
    };

    public static string ToWireString(this ExportScope value) => value switch
    {
        ExportScope.Single => "single",
        _ => "all"
    };

    public static ExportScope ParseExportScope(string? value, ExportScope fallback = ExportScope.All) => value switch
    {
        "single" => ExportScope.Single,
        "all" => ExportScope.All,
        _ => fallback
    };

    public static string ToWireString(this StartupRestoreMode value) => value switch
    {
        StartupRestoreMode.ConfirmBanner => "confirm-banner",
        StartupRestoreMode.AlwaysNew => "always-new",
        _ => "auto-restore"
    };

    public static StartupRestoreMode ParseStartupRestoreMode(string? value, StartupRestoreMode fallback = StartupRestoreMode.AutoRestore) => value switch
    {
        "confirm-banner" => StartupRestoreMode.ConfirmBanner,
        "always-new" => StartupRestoreMode.AlwaysNew,
        "auto-restore" => StartupRestoreMode.AutoRestore,
        _ => fallback
    };
}
