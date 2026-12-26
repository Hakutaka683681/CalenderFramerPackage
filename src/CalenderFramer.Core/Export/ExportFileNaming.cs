using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Export;

/// <summary>
/// HTML v2.0 互換の出力ファイル名および ZIP 内エントリ名を生成するヘルパー。
/// </summary>
public static class ExportFileNaming
{
    public static string GetPeriodFileTag(int year, int startMonth) =>
        startMonth > 1
            ? $"{year}-{year + 1}_m{startMonth:D2}"
            : $"{year}";

    public static bool WillProduceZipArchive(CalendarState state, ExportFormat format, ExportScope scope, bool isEditingCover)
    {
        if (format == ExportFormat.Pdf)
        {
            return false;
        }

        if (scope == ExportScope.Single)
        {
            return false;
        }

        var includeCover = state.Cover.Enabled;
        var totalCount = state.Sheets.Count + (includeCover ? 1 : 0);
        return totalCount > 1;
    }

    public static string GetDefaultFileName(
        CalendarState state,
        ExportFormat format,
        ExportScope scope,
        bool isEditingCover)
    {
        var periodTag = GetPeriodFileTag(state.Year, state.StartMonth);
        var modeTag = state.Mode.ToWireString();
        var isCoverSingle = scope == ExportScope.Single && state.Cover.Enabled && isEditingCover;

        if (format == ExportFormat.Pdf)
        {
            if (isCoverSingle)
            {
                return $"CalenderFramer_{periodTag}_{modeTag}_cover.pdf";
            }

            if (scope == ExportScope.Single)
            {
                var idx = Math.Clamp(state.SelectedSheetIndex, 0, Math.Max(0, state.Sheets.Count - 1));
                var sheetNum = state.Sheets.Count > 0 ? state.Sheets[idx].SheetIndex + 1 : 1;
                return $"CalenderFramer_{periodTag}_{modeTag}_sheet{sheetNum:D2}.pdf";
            }

            var suffix = state.Cover.Enabled ? "all_with_cover" : "all";
            return $"CalenderFramer_{periodTag}_{modeTag}_{suffix}.pdf";
        }

        var ext = format == ExportFormat.Png ? "png" : "jpg";
        var fmtLabel = format == ExportFormat.Png ? "PNG" : "JPG";

        if (isCoverSingle)
        {
            return $"CalenderFramer_{periodTag}_{modeTag}_cover.{ext}";
        }

        if (scope == ExportScope.Single)
        {
            var idx = Math.Clamp(state.SelectedSheetIndex, 0, Math.Max(0, state.Sheets.Count - 1));
            var sheetNum = state.Sheets.Count > 0 ? state.Sheets[idx].SheetIndex + 1 : 1;
            return $"CalenderFramer_{periodTag}_{modeTag}_sheet{sheetNum:D2}.{ext}";
        }

        var totalCount = state.Sheets.Count + (state.Cover.Enabled ? 1 : 0);
        if (totalCount == 1 && !state.Cover.Enabled && state.Sheets.Count == 1)
        {
            return $"CalenderFramer_{periodTag}_{modeTag}_sheet{state.Sheets[0].SheetIndex + 1:D2}.{ext}";
        }

        return $"CalenderFramer_{periodTag}_{modeTag}_{fmtLabel}_all.zip";
    }

    public static string GetZipCoverEntryName(string periodTag, CalendarMode mode, ExportFormat format)
    {
        var ext = format == ExportFormat.Png ? "png" : "jpg";
        return $"CalenderFramer_{periodTag}_{mode.ToWireString()}_00_cover.{ext}";
    }

    public static string GetZipSheetEntryName(string periodTag, CalendarMode mode, int sheetIndex, ExportFormat format)
    {
        var ext = format == ExportFormat.Png ? "png" : "jpg";
        return $"CalenderFramer_{periodTag}_{mode.ToWireString()}_sheet{sheetIndex + 1:D2}.{ext}";
    }
}
