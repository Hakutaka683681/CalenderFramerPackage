using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Layout;

/// <summary>
/// 1em あたりの描画幅比率を計測するための抽象インターフェース（Core は描画ライブラリ非依存）。
/// </summary>
public interface ITextMeasurer
{
    double MeasureEmRatio(string text, FontStyleId fontStyle, int fontWeight = 600);
}
