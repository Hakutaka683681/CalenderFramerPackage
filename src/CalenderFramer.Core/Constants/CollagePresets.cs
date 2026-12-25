using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Constants;

public static class CollagePresets
{
    public static readonly IReadOnlyList<CollagePreset> Ordered =
    [
        new(CollagePresetId.Single, "1枚", "1枚 (単枠)", 1),
        new(CollagePresetId.Grid2H, "左右2枚", "2枚 (左右分割)", 2),
        new(CollagePresetId.Grid2V, "上下2枚", "2枚 (上下分割)", 2),
        new(CollagePresetId.Grid3, "3枚", "3枚 (左大1＋右縦2)", 3),
        new(CollagePresetId.Grid4, "4枚", "4枚 (2×2グリッド)", 4)
    ];

    public static readonly IReadOnlyDictionary<CollagePresetId, CollagePreset> All =
        Ordered.ToDictionary(static p => p.Id);

    public static CollagePreset GetById(CollagePresetId id) =>
        All.TryGetValue(id, out var preset) ? preset : All[CollagePresetId.Single];
}
