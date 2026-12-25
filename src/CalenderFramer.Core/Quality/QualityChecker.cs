using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Quality;

/// <summary>
/// 書き出し前の全対象シート・複数枠コラージュ・表紙の写真配置および実効 DPI を横断検査する。
/// </summary>
public static class QualityChecker
{
    public static QualityReport AnalyzeSheets(CalendarState state, ExportScope scope = ExportScope.All)
    {
        var isCoverSingle = scope == ExportScope.Single
            && state.Cover.Enabled
            && state.EditingTarget == EditingTarget.Cover;
        var includeCover = state.Cover.Enabled && (scope == ExportScope.All || isCoverSingle);

        IReadOnlyList<CalendarSheet> targets;
        if (isCoverSingle || state.Sheets.Count == 0)
        {
            targets = [];
        }
        else if (scope == ExportScope.Single)
        {
            var idx = Math.Clamp(state.SelectedSheetIndex, 0, state.Sheets.Count - 1);
            targets = [state.Sheets[idx]];
        }
        else
        {
            targets = state.Sheets;
        }

        var safe = Units.GetSafeCanvasSize(state.Canvas.WidthMm, state.Canvas.HeightMm, state.Canvas.Dpi);
        var items = new List<QualityCheckItem>();
        var okCount = 0;
        var warnCount = 0;
        var dangerCount = 0;
        var emptyCount = 0;

        void PushResult(
            bool isCover,
            int sheetIndex,
            int slotIndex,
            string title,
            string? photoId,
            PhotoTransform photoTransform,
            RectMm photoFrame)
        {
            if (string.IsNullOrEmpty(photoId) || !state.PhotoAssets.TryGetValue(photoId, out var asset))
            {
                emptyCount++;
                warnCount++;
                items.Add(new QualityCheckItem(
                    IsCover: isCover,
                    SheetIndex: sheetIndex,
                    SlotIndex: slotIndex,
                    Title: title,
                    Code: QualityIssueCode.NoPhoto,
                    Level: DpiStatusLevel.Warn,
                    BadgeText: "写真未設定",
                    Detail: "白紙枠として出力されます",
                    EffectiveDpi: null));
                return;
            }

            var place = PhotoTransformMath.ComputePlacement(photoFrame, asset.NaturalWidth, asset.NaturalHeight, photoTransform);
            var status = PhotoTransformMath.GetDpiStatus(place.EffectiveDpi, state.Canvas.Dpi);

            switch (status.Level)
            {
                case DpiStatusLevel.Danger:
                    dangerCount++;
                    items.Add(new QualityCheckItem(
                        IsCover: isCover,
                        SheetIndex: sheetIndex,
                        SlotIndex: slotIndex,
                        Title: title,
                        Code: QualityIssueCode.LowDpiDanger,
                        Level: DpiStatusLevel.Danger,
                        BadgeText: $"{place.EffectiveDpi} dpi",
                        Detail: $"解像度不足 ({asset.Name})",
                        EffectiveDpi: place.EffectiveDpi));
                    break;
                case DpiStatusLevel.Warn:
                    warnCount++;
                    items.Add(new QualityCheckItem(
                        IsCover: isCover,
                        SheetIndex: sheetIndex,
                        SlotIndex: slotIndex,
                        Title: title,
                        Code: QualityIssueCode.LowDpiWarn,
                        Level: DpiStatusLevel.Warn,
                        BadgeText: $"{place.EffectiveDpi} dpi",
                        Detail: $"やや低め ({asset.Name})",
                        EffectiveDpi: place.EffectiveDpi));
                    break;
                default:
                    okCount++;
                    items.Add(new QualityCheckItem(
                        IsCover: isCover,
                        SheetIndex: sheetIndex,
                        SlotIndex: slotIndex,
                        Title: title,
                        Code: QualityIssueCode.Ok,
                        Level: DpiStatusLevel.Ok,
                        BadgeText: $"{place.EffectiveDpi} dpi",
                        Detail: $"良好 ({asset.Name})",
                        EffectiveDpi: place.EffectiveDpi));
                    break;
            }
        }

        if (includeCover)
        {
            var coverGeom = CoverLayoutCalculator.Compute(
                state.Canvas,
                state.Layout,
                state.Cover,
                state.Label,
                state.Year,
                state.StartMonth);
            PushResult(true, -1, 0, "表紙", state.Cover.PhotoId, state.Cover.PhotoTransform, coverGeom.PhotoFrame);
        }

        foreach (var sheet in targets)
        {
            var baseTitle = $"#{sheet.SheetIndex + 1} {LabelFormatter.GetSheetShortTitle(sheet.Months, state.Label, state.Year, state.StartMonth)}";
            var geom = LayoutEngine.ComputeSheetLayout(state.Canvas, state.Layout, state.Mode, sheet.Months, state.Label);
            if (geom.PhotoSlots.Count <= 1)
            {
                var sd0 = SlotAccessor.GetSlot(sheet, 0);
                PushResult(false, sheet.SheetIndex, 0, baseTitle, sd0.PhotoId, sd0.PhotoTransform, geom.PhotoFrame);
            }
            else
            {
                foreach (var slot in geom.PhotoSlots)
                {
                    var sd = SlotAccessor.GetSlot(sheet, slot.Index);
                    PushResult(
                        false,
                        sheet.SheetIndex,
                        slot.Index,
                        $"{baseTitle} [枠{slot.Index + 1}]",
                        sd.PhotoId,
                        sd.PhotoTransform,
                        slot.Frame);
                }
            }
        }

        return new QualityReport(
            TotalSheets: targets.Count + (includeCover ? 1 : 0),
            OkCount: okCount,
            WarnCount: warnCount,
            DangerCount: dangerCount,
            EmptyCount: emptyCount,
            Items: items,
            IsCanvasClamped: safe.IsClamped,
            SafeWidthPx: safe.WidthPx,
            SafeHeightPx: safe.HeightPx);
    }
}
