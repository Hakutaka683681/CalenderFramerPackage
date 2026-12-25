using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Constants;

public sealed record CalendarTemplateData(
    CalendarMode Mode,
    CanvasConfig Canvas,
    LabelConfig Label,
    LayoutConfig Layout,
    CoverConfig Cover);

public sealed record CalendarTemplateDefinition(
    string Id,
    string Name,
    string Description,
    bool IsBuiltin,
    CalendarTemplateData Data);
