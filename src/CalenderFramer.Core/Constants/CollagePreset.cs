using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Constants;

public sealed record CollagePreset(
    CollagePresetId Id,
    string Label,
    string FullLabel,
    int SlotCount);
