using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.Abstractions;

/// <summary>
/// シートおよび表紙を画像バイト列へレンダリングする抽象契約。
/// </summary>
public interface ISheetRenderer
{
    RenderedImageResult RenderSheetToImageBytes(
        CalendarSheet sheet,
        CalendarState state,
        ExportFormat format = ExportFormat.Jpg,
        int jpegQuality = 92);

    RenderedImageResult RenderCoverToImageBytes(
        CalendarState state,
        ExportFormat format = ExportFormat.Jpg,
        int jpegQuality = 92);
}
