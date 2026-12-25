namespace CalenderFramer.Core.Constants;

public static class CanvasPresets
{
    public static readonly IReadOnlyList<CanvasPreset> Ordered =
    [
        new("a4", "A4", "A4 (210 × 297 mm)", 210, 297, 0),
        new("a3", "A3", "A3 (297 × 420 mm)", 297, 420, 0),
        new("b5", "B5", "B5 (182 × 257 mm)", 182, 257, 0),
        new("postcard", "ハガキ", "ハガキ (100 × 148 mm)", 100, 148, 0),
        new("l-size", "L判", "L判 (89 × 127 mm)", 89, 127, 0),
        new("2l-size", "2L判", "2L判 (127 × 178 mm)", 127, 178, 0),
        new("cd-square", "卓上CD", "卓上CD正方形 (120 × 120 mm)", 120, 120, 0),
        new("print-a4-bleed", "A4+3mm", "入稿用 A4＋塗りたし3mm (216 × 303 mm)", 216, 303, 3),
        new("print-a3-bleed", "A3+3mm", "入稿用 A3＋塗りたし3mm (303 × 426 mm)", 303, 426, 3),
        new("print-postcard-bleed", "ハガキ+3mm", "入稿用 ハガキ＋塗りたし3mm (106 × 154 mm)", 106, 154, 3),
        new("print-cd-bleed", "CD+3mm", "入稿用 卓上CD＋塗りたし3mm (126 × 126 mm)", 126, 126, 3),
        new("custom", "カスタム", "カスタムサイズ", 210, 297, 0)
    ];

    public static readonly IReadOnlyDictionary<string, CanvasPreset> All =
        Ordered.ToDictionary(static p => p.Id, StringComparer.Ordinal);

    public static readonly IReadOnlyDictionary<string, string> BleedPresetPairs =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["a4"] = "print-a4-bleed",
            ["a3"] = "print-a3-bleed",
            ["postcard"] = "print-postcard-bleed",
            ["cd-square"] = "print-cd-bleed"
        };

    public static readonly IReadOnlyDictionary<string, string> UnbleedPresetPairs =
        BleedPresetPairs.ToDictionary(static kv => kv.Value, static kv => kv.Key, StringComparer.Ordinal);

    public static CanvasPreset GetById(string? id)
    {
        if (id is not null && All.TryGetValue(id, out var preset))
        {
            return preset;
        }

        return All["a4"];
    }
}
