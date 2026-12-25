using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Constants;

public static class FontStylePresets
{
    public static readonly IReadOnlyList<FontStylePreset> Ordered =
    [
        new(
            FontStyleId.Gothic,
            "ゴシック体（標準・モダン）",
            "\"Noto Sans JP\", \"M PLUS 1p\", \"Yu Gothic UI\", \"Meiryo\", \"Hiragino Sans\", sans-serif",
            RegularFileName: "NotoSansJP-Regular.ttf",
            MediumFileName: "NotoSansJP-Medium.ttf",
            BoldFileName: "NotoSansJP-Bold.ttf"),
        new(
            FontStyleId.Mincho,
            "明朝体（上品・クラシック）",
            "\"Yu Mincho\", \"YuMincho\", \"Hiragino Mincho ProN\", \"MS PMincho\", \"Noto Serif JP\", Georgia, serif",
            RegularFileName: "NotoSerifJP-Regular.ttf",
            MediumFileName: "NotoSerifJP-Medium.ttf",
            BoldFileName: "NotoSerifJP-Bold.ttf"),
        new(
            FontStyleId.Rounded,
            "丸ゴシック体（やわらかい）",
            "\"HGMaruGothicMPRO\", \"Hiragino Maru Gothic ProN\", \"Kosugi Maru\", \"BIZ UDGothic\", \"Yu Gothic UI\", \"Meiryo\", sans-serif",
            RegularFileName: "MPLUSRounded1c-Regular.ttf",
            MediumFileName: "MPLUSRounded1c-Medium.ttf",
            BoldFileName: "MPLUSRounded1c-Bold.ttf"),
        new(
            FontStyleId.Serif,
            "欧文セリフ調（ギャラリー風）",
            "Georgia, \"Times New Roman\", \"Yu Mincho\", \"Hiragino Mincho ProN\", serif",
            RegularFileName: "Lora-Regular.ttf",
            MediumFileName: "Lora-Medium.ttf",
            BoldFileName: "Lora-Bold.ttf",
            FallbackRegularFileName: "NotoSerifJP-Regular.ttf",
            FallbackMediumFileName: "NotoSerifJP-Medium.ttf",
            FallbackBoldFileName: "NotoSerifJP-Bold.ttf"),
        new(
            FontStyleId.Mono,
            "等幅・数字強調（ミニマル）",
            "\"Cascadia Mono\", \"Consolas\", \"BIZ UDGothic\", \"Yu Gothic UI\", \"Meiryo\", monospace",
            RegularFileName: "BIZUDGothic-Regular.ttf",
            MediumFileName: "BIZUDGothic-Regular.ttf",
            BoldFileName: "BIZUDGothic-Bold.ttf")
    ];

    public static readonly IReadOnlyDictionary<FontStyleId, FontStylePreset> All =
        Ordered.ToDictionary(static p => p.Id);

    public static FontStylePreset GetById(FontStyleId id) =>
        All.TryGetValue(id, out var preset) ? preset : All[FontStyleId.Gothic];
}
