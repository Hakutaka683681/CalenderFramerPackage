namespace CalenderFramer.Core.Models;

public sealed record QualityCheckItem(
    bool IsCover,
    int SheetIndex,
    int SlotIndex,
    string Title,
    QualityIssueCode Code,
    DpiStatusLevel Level,
    string BadgeText,
    string Detail,
    int? EffectiveDpi);
