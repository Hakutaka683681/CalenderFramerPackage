using CalenderFramer.Core.Models;

namespace CalenderFramer.Application.Abstractions;

public sealed record ExportRequest(
    ExportFormat Format,
    ExportScope Scope,
    int SelectedSheetIndex,
    bool IsEditingCover,
    string DestinationFilePath,
    int JpegQuality = 92,
    bool RasterizeOverlayText = false);
