using Avalonia.Input;

namespace CalenderFramer.Desktop.Controls;

/// <summary>
/// アプリ内ドラッグ&amp;ドロップで使用するカスタム DataFormat 定義。
/// Avalonia 11.3.24 の識別子規約 ([A-Za-z0-9.-]+) に準拠する。
/// </summary>
public static class CalenderDragFormats
{
    public static readonly DataFormat<string> PhotoId =
        DataFormat.CreateStringApplicationFormat("calenderframer.photo-id");

    public static readonly DataFormat<string> SheetIndex =
        DataFormat.CreateStringApplicationFormat("calenderframer.sheet-index");
}
