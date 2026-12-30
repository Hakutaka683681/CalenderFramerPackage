namespace CalenderFramer.Core.Models;

public enum CalendarMode
{
    Mode1M,
    Mode2M,
    Mode3M
}

public enum EditingTarget
{
    Sheet,
    Cover
}

public enum InspectorTab
{
    Canvas,
    Photo,
    Label,
    Layout
}

public enum PaperOrientation
{
    Portrait,
    Landscape
}

public enum DisplayUnit
{
    Mm,
    Px
}

public enum WeekStart
{
    Sunday,
    Monday
}

public enum WeekdayFormat
{
    JaShort,
    EnShort,
    EnUpper,
    EnInitial,
    JaFull,
    EnFull,
    Custom
}

public enum MonthFormat
{
    JaNum,
    Num,
    NumPadded,
    EnShort,
    EnUpper,
    EnFull,
    JaTraditional,
    Custom
}

public enum FontStyleId
{
    Gothic,
    Mincho,
    Rounded,
    Serif,
    Mono
}

public enum HorizontalTextAlign
{
    Left,
    Center,
    Right
}

public enum LayoutTemplateId
{
    PhotoTop,
    PhotoBottom,
    PhotoRight,
    PhotoLeft
}

public enum CollagePresetId
{
    Single,
    Grid2H,
    Grid2V,
    Grid3,
    Grid4
}

public enum CoverLayoutStyle
{
    PhotoTop,
    PhotoBottom,
    FullBleedOverlay
}

public enum PhotoFitMode
{
    Cover,
    Contain
}

public enum DpiStatusLevel
{
    Ok,
    Warn,
    Danger
}

public enum QualityIssueCode
{
    Ok,
    NoPhoto,
    LowDpiWarn,
    LowDpiDanger
}

public enum ExportFormat
{
    Pdf,
    Jpg,
    Png
}

public enum ExportScope
{
    All,
    Single
}

public enum StartupRestoreMode
{
    AutoRestore,
    ConfirmBanner,
    AlwaysNew
}
