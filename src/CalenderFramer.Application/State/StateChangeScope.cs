namespace CalenderFramer.Application.State;

/// <summary>
/// ストア状態変更通知の対象スコープ（UI 間の直接参照を排除し必要箇所のみ再描画する）。
/// </summary>
public enum StateChangeScope
{
    All,
    PreviewOnly,
    PhotoTransformLive,
    SheetListOnly,
    Inspector,
    ToolbarOnly
}
