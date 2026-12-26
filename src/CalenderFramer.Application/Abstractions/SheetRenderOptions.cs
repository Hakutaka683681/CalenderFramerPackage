namespace CalenderFramer.Application.Abstractions;

/// <summary>
/// プレビュー描画と書き出し描画の動作差を制御するオプション。
/// </summary>
public sealed record SheetRenderOptions(
    bool IsPreview,
    bool UseFullResolutionPhotos,
    bool DrawSeparators = true,
    int PdfPhotoDpi = 0)
{
    public static readonly SheetRenderOptions Preview = new(
        IsPreview: true,
        UseFullResolutionPhotos: false,
        DrawSeparators: true,
        PdfPhotoDpi: 0);

    public static readonly SheetRenderOptions Export = new(
        IsPreview: false,
        UseFullResolutionPhotos: true,
        DrawSeparators: true,
        PdfPhotoDpi: 0);

    public static SheetRenderOptions CreatePdfExport(int targetDpi) => new(
        IsPreview: false,
        UseFullResolutionPhotos: true,
        DrawSeparators: true,
        PdfPhotoDpi: Math.Max(72, targetDpi));
}
