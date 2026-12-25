using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Constants;

public sealed record ModeSpec(
    CalendarMode Mode,
    string Label,
    int SheetCount,
    int MonthsPerSheet);
