using System.Globalization;
using System.Text;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Layout;

/// <summary>
/// 描画バックエンド非依存の書記素クラスタ単位フォールバック文字幅計測器。
/// </summary>
public sealed class FallbackTextMeasurer : ITextMeasurer
{
    public static readonly FallbackTextMeasurer Instance = new();

    private FallbackTextMeasurer()
    {
    }

    public double MeasureEmRatio(string text, FontStyleId fontStyle, int fontWeight = 600)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0.0;
        }

        var ratio = 0.0;
        var enumerator = StringInfo.GetTextElementEnumerator(text);
        while (enumerator.MoveNext())
        {
            var element = enumerator.GetTextElement();
            if (Rune.DecodeFromUtf16(element, out var rune, out _) == System.Buffers.OperationStatus.Done
                && rune.Value <= 0x00FF)
            {
                ratio += 0.62;
            }
            else
            {
                ratio += 1.02;
            }
        }

        return ratio;
    }
}
