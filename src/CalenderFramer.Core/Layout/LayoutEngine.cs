using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Layout;

/// <summary>
/// 単一 mm 座標系で本編シート領域・コラージュ枠・キャプション帯・6 週カレンダーブロック・描画モデルを算出する。
/// </summary>
public static class LayoutEngine
{
    public static PrintGuidesGeometry ComputePrintGuides(CanvasConfig canvasConfig, ViewConfig? viewConfig = null) =>
        PrintGuidesCalculator.Compute(canvasConfig, viewConfig);

    public static CoverLayoutGeometry ComputeCoverLayout(
        CanvasConfig canvasConfig,
        LayoutConfig? layoutConfig,
        CoverConfig? coverConfig,
        LabelConfig? labelConfig,
        int baseYear,
        int startMonth = 1) =>
        CoverLayoutCalculator.Compute(canvasConfig, layoutConfig, coverConfig, labelConfig, baseYear, startMonth);

    public static PhotoFrameStyle ComputePhotoFrameStyle(
        RectMm photoFrame,
        CanvasConfig canvasConfig,
        LayoutConfig? layoutConfig)
    {
        var rawRadius = Math.Clamp(
            layoutConfig?.PhotoRadiusMm ?? 0.0,
            0.0,
            Math.Min(12.0, Math.Min(photoFrame.W / 2.0, photoFrame.H / 2.0)));
        var borderWidthMm = Math.Clamp(
            layoutConfig?.PhotoBorderWidthMm ?? 0.0,
            0.0,
            Math.Min(4.0, Math.Min(photoFrame.W / 4.0, photoFrame.H / 4.0)));
        var borderColor = HexColor.Normalize(layoutConfig?.PhotoBorderColor, "#CBD5E1");
        var borderless = layoutConfig?.PhotoBorderless ?? false;

        const double eps = 0.01;
        var touchTop = borderless && photoFrame.Y <= eps;
        var touchLeft = borderless && photoFrame.X <= eps;
        var touchRight = borderless && photoFrame.Right >= canvasConfig.WidthMm - eps;
        var touchBottom = borderless && photoFrame.Bottom >= canvasConfig.HeightMm - eps;

        var radii = new CornerRadiiMm(
            TopLeft: (touchTop || touchLeft) ? 0.0 : rawRadius,
            TopRight: (touchTop || touchRight) ? 0.0 : rawRadius,
            BottomRight: (touchBottom || touchRight) ? 0.0 : rawRadius,
            BottomLeft: (touchBottom || touchLeft) ? 0.0 : rawRadius);

        var edges = new EdgeFlags(
            Top: !touchTop,
            Right: !touchRight,
            Bottom: !touchBottom,
            Left: !touchLeft);

        var maxRadius = Math.Max(Math.Max(radii.TopLeft, radii.TopRight), Math.Max(radii.BottomRight, radii.BottomLeft));
        var isFullBorder = edges.Top && edges.Right && edges.Bottom && edges.Left;

        return new PhotoFrameStyle(radii, maxRadius, borderWidthMm, borderColor, edges, isFullBorder);
    }

    public static IReadOnlyList<PhotoSlotLayout> ComputePhotoSlots(
        RectMm photoFrame,
        CollagePresetId collagePreset,
        CanvasConfig canvasConfig,
        LayoutConfig? layoutConfig)
    {
        var effectiveLayout = layoutConfig ?? new LayoutConfig();
        var pf = photoFrame;
        var slotGap = Math.Clamp(Math.Min(pf.W, pf.H) * 0.028, 1.2, 3.5);
        RectMm[] rects;

        switch (collagePreset)
        {
            case CollagePresetId.Grid2H:
            {
                var w = Math.Max(2.0, (pf.W - slotGap) / 2.0);
                rects =
                [
                    new(pf.X, pf.Y, w, pf.H),
                    new(pf.X + w + slotGap, pf.Y, w, pf.H)
                ];
                break;
            }
            case CollagePresetId.Grid2V:
            {
                var h = Math.Max(2.0, (pf.H - slotGap) / 2.0);
                rects =
                [
                    new(pf.X, pf.Y, pf.W, h),
                    new(pf.X, pf.Y + h + slotGap, pf.W, h)
                ];
                break;
            }
            case CollagePresetId.Grid3:
            {
                var leftW = Math.Max(2.0, (pf.W - slotGap) * 0.56);
                var rightW = Math.Max(2.0, pf.W - slotGap - leftW);
                var rightH = Math.Max(2.0, (pf.H - slotGap) / 2.0);
                rects =
                [
                    new(pf.X, pf.Y, leftW, pf.H),
                    new(pf.X + leftW + slotGap, pf.Y, rightW, rightH),
                    new(pf.X + leftW + slotGap, pf.Y + rightH + slotGap, rightW, rightH)
                ];
                break;
            }
            case CollagePresetId.Grid4:
            {
                var w = Math.Max(2.0, (pf.W - slotGap) / 2.0);
                var h = Math.Max(2.0, (pf.H - slotGap) / 2.0);
                rects =
                [
                    new(pf.X, pf.Y, w, h),
                    new(pf.X + w + slotGap, pf.Y, w, h),
                    new(pf.X, pf.Y + h + slotGap, w, h),
                    new(pf.X + w + slotGap, pf.Y + h + slotGap, w, h)
                ];
                break;
            }
            default:
                rects = [pf];
                break;
        }

        var result = new PhotoSlotLayout[rects.Length];
        for (var i = 0; i < rects.Length; i++)
        {
            result[i] = new PhotoSlotLayout(i, rects[i], ComputePhotoFrameStyle(rects[i], canvasConfig, effectiveLayout));
        }

        return result;
    }

    public static string ResolveSheetCaption(CalendarSheet? sheet, CalendarState? state)
    {
        if (state is null || !state.Layout.ShowPhotoCaption)
        {
            return string.Empty;
        }

        var manual = (sheet?.Caption ?? string.Empty).Trim();
        if (manual.Length > 0)
        {
            return manual.Length > AppConstants.MaxCaptionLength
                ? manual[..AppConstants.MaxCaptionLength]
                : manual;
        }

        if (state.Layout.AutoCaptionFromExif && sheet is not null)
        {
            var slotCount = CollagePresets.GetById(state.Layout.CollagePreset).SlotCount;
            for (var si = 0; si < slotCount; si++)
            {
                var sd = SlotAccessor.GetSlot(sheet, si);
                if (string.IsNullOrEmpty(sd.PhotoId))
                {
                    continue;
                }

                if (state.PhotoAssets.TryGetValue(sd.PhotoId, out var asset) && !string.IsNullOrEmpty(asset.ExifDate?.DateStr))
                {
                    return asset.ExifDate.DateStr;
                }
            }
        }

        return string.Empty;
    }

    public static (RectMm PhotoFrame, RectMm CalendarArea, CaptionLayout? CaptionRect) ComputeSheetRegions(
        CanvasConfig canvasConfig,
        LayoutConfig layoutConfig)
    {
        var w = canvasConfig.WidthMm;
        var h = canvasConfig.HeightMm;
        var bleed = Math.Max(0.0, canvasConfig.BleedMm);
        var margin = Math.Min(layoutConfig.MarginMm, Math.Min(w, h) * 0.16);
        var safeInset = bleed + margin;
        var innerX = Math.Min(safeInset, w * 0.22);
        var innerY = Math.Min(safeInset, h * 0.22);
        var innerW = Math.Max(4.0, w - (innerX * 2.0));
        var innerH = Math.Max(4.0, h - (innerY * 2.0));

        var ratio = Math.Clamp(layoutConfig.PhotoRatio, 0.35, 0.78);
        var tpl = layoutConfig.TemplateId;
        var isVertical = tpl is LayoutTemplateId.PhotoTop or LayoutTemplateId.PhotoBottom;
        var rawGap = Math.Clamp(Math.Min(w, h) * 0.025, 0.8, 6.0);
        var maxSafeGap = isVertical ? Math.Max(0.0, innerH * 0.12) : Math.Max(0.0, innerW * 0.12);
        var gap = Math.Min(rawGap, maxSafeGap);
        var borderless = layoutConfig.PhotoBorderless;
        var showCaption = layoutConfig.ShowPhotoCaption;
        var captionBandH = showCaption ? Math.Clamp(Math.Min(w, h) * 0.026, 2.0, 6.2) : 0.0;
        var captionGap = showCaption ? Math.Min(1.4, Math.Min(w, h) * 0.015) : 0.0;

        RectMm photoFrame;
        RectMm calendarArea;
        CaptionLayout? captionRect = null;

        switch (tpl)
        {
            case LayoutTemplateId.PhotoBottom:
                if (borderless)
                {
                    var spanH = Math.Max(4.0, h - innerY - gap);
                    var pH = spanH * ratio;
                    var cH = Math.Max(1.0, spanH - pH);
                    calendarArea = new RectMm(innerX, innerY, innerW, cH);
                    photoFrame = new RectMm(0.0, h - pH, w, pH);
                }
                else
                {
                    var spanH = Math.Max(4.0, innerH - gap);
                    var pH = spanH * ratio;
                    var cH = Math.Max(1.0, spanH - pH);
                    calendarArea = new RectMm(innerX, innerY, innerW, cH);
                    photoFrame = new RectMm(innerX, innerY + cH + gap, innerW, pH);
                }
                break;

            case LayoutTemplateId.PhotoLeft:
                if (borderless)
                {
                    var spanW = Math.Max(4.0, w - innerX - gap);
                    var pW = spanW * ratio;
                    var cW = Math.Max(1.0, spanW - pW);
                    photoFrame = new RectMm(0.0, 0.0, pW, h);
                    calendarArea = new RectMm(pW + gap, innerY, cW, innerH);
                }
                else
                {
                    var spanW = Math.Max(4.0, innerW - gap);
                    var pW = spanW * ratio;
                    var cW = Math.Max(1.0, spanW - pW);
                    photoFrame = new RectMm(innerX, innerY, pW, innerH);
                    calendarArea = new RectMm(innerX + pW + gap, innerY, cW, innerH);
                }
                break;

            case LayoutTemplateId.PhotoRight:
                if (borderless)
                {
                    var spanW = Math.Max(4.0, w - innerX - gap);
                    var pW = spanW * ratio;
                    var cW = Math.Max(1.0, spanW - pW);
                    calendarArea = new RectMm(innerX, innerY, cW, innerH);
                    photoFrame = new RectMm(w - pW, 0.0, pW, h);
                }
                else
                {
                    var spanW = Math.Max(4.0, innerW - gap);
                    var pW = spanW * ratio;
                    var cW = Math.Max(1.0, spanW - pW);
                    calendarArea = new RectMm(innerX, innerY, cW, innerH);
                    photoFrame = new RectMm(innerX + cW + gap, innerY, pW, innerH);
                }
                break;

            default: // PhotoTop
                if (borderless)
                {
                    var spanH = Math.Max(4.0, h - innerY - gap);
                    var pH = spanH * ratio;
                    var cH = Math.Max(1.0, spanH - pH);
                    photoFrame = new RectMm(0.0, 0.0, w, pH);
                    calendarArea = new RectMm(innerX, pH + gap, innerW, cH);
                }
                else
                {
                    var spanH = Math.Max(4.0, innerH - gap);
                    var pH = spanH * ratio;
                    var cH = Math.Max(1.0, spanH - pH);
                    photoFrame = new RectMm(innerX, innerY, innerW, pH);
                    calendarArea = new RectMm(innerX, innerY + pH + gap, innerW, cH);
                }
                break;
        }

        if (showCaption)
        {
            var capX = borderless && (tpl is LayoutTemplateId.PhotoTop or LayoutTemplateId.PhotoBottom)
                ? innerX
                : (borderless && tpl == LayoutTemplateId.PhotoLeft ? innerX : photoFrame.X);
            var capW = borderless && (tpl is LayoutTemplateId.PhotoTop or LayoutTemplateId.PhotoBottom)
                ? innerW
                : (borderless && (tpl is LayoutTemplateId.PhotoLeft or LayoutTemplateId.PhotoRight)
                    ? Math.Max(4.0, photoFrame.W - innerX)
                    : photoFrame.W);

            if (tpl == LayoutTemplateId.PhotoTop)
            {
                var pad = captionGap * 0.6;
                var maxCapFromCal = calendarArea.H - 6.0 - (pad * 2.0);
                var availH = Math.Min(captionBandH, maxCapFromCal);
                if (availH >= 1.8 && calendarArea.H >= 8.5)
                {
                    var capY = photoFrame.Y + photoFrame.H + pad;
                    var nextCalY = capY + availH + pad;
                    var nextCalH = (h - innerY) - nextCalY;
                    if (nextCalH >= 6.0)
                    {
                        captionRect = new CaptionLayout(
                            X: capX,
                            Y: capY,
                            W: capW,
                            H: availH,
                            FontSizeMm: Math.Clamp(availH * 0.56, 1.3, 3.4));
                        calendarArea = new RectMm(calendarArea.X, nextCalY, calendarArea.W, nextCalH);
                    }
                }
            }
            else if (tpl == LayoutTemplateId.PhotoBottom)
            {
                var pad = captionGap * 0.6;
                var maxCapFromPhoto = photoFrame.H - 4.0 - (pad * 2.0);
                var availH = Math.Min(captionBandH, maxCapFromPhoto);
                if (availH >= 1.8 && photoFrame.H >= 8.0)
                {
                    var shift = availH + (pad * 2.0);
                    var capY = photoFrame.Y + (pad * 0.5);
                    photoFrame = new RectMm(photoFrame.X, photoFrame.Y + shift, photoFrame.W, photoFrame.H - shift);
                    captionRect = new CaptionLayout(
                        X: capX,
                        Y: capY,
                        W: capW,
                        H: availH,
                        FontSizeMm: Math.Clamp(availH * 0.56, 1.3, 3.4));
                }
            }
            else
            {
                var availH = Math.Min(captionBandH, photoFrame.H * 0.10);
                var capInsetX = borderless && tpl == LayoutTemplateId.PhotoRight ? photoFrame.X : capX;
                var nextPhotoH = photoFrame.H - availH - captionGap;
                if (availH >= 1.8 && nextPhotoH >= 4.0)
                {
                    photoFrame = new RectMm(photoFrame.X, photoFrame.Y, photoFrame.W, nextPhotoH);
                    captionRect = new CaptionLayout(
                        X: capInsetX,
                        Y: photoFrame.Y + photoFrame.H + (captionGap * 0.6),
                        W: capW,
                        H: availH,
                        FontSizeMm: Math.Clamp(availH * 0.56, 1.3, 3.4));
                }
            }
        }

        return (photoFrame, calendarArea, captionRect);
    }

    public static IReadOnlyList<CalendarBlockGeometry> ComputeCalendarBlocks(
        RectMm calendarArea,
        IReadOnlyList<int> months,
        LabelConfig? labelConfig = null,
        double? legacySingleFontScale = null)
    {
        var count = months.Count;
        var cols = count;
        var rows = 1;

        if (count == 2)
        {
            var horizMin = Math.Min((calendarArea.W / 2.0) / 7.0, calendarArea.H / 8.0);
            var vertMin = Math.Min(calendarArea.W / 7.0, (calendarArea.H / 2.0) / 8.0);
            if (vertMin > horizMin * 1.05)
            {
                cols = 1;
                rows = 2;
            }
        }
        else if (count == 3)
        {
            var horizMin = Math.Min((calendarArea.W / 3.0) / 7.0, calendarArea.H / 8.0);
            var vertMin = Math.Min(calendarArea.W / 7.0, (calendarArea.H / 3.0) / 8.0);
            if (vertMin > horizMin * 1.05)
            {
                cols = 1;
                rows = 3;
            }
        }

        var rawGapX = cols > 1 ? Math.Clamp(calendarArea.W * 0.028, 0.6, 6.0) : 0.0;
        var rawGapY = rows > 1 ? Math.Clamp(calendarArea.H * 0.03, 0.6, 5.0) : 0.0;
        var blockGapX = cols > 1 ? Math.Min(rawGapX, (calendarArea.W * 0.08) / (cols - 1)) : 0.0;
        var blockGapY = rows > 1 ? Math.Min(rawGapY, (calendarArea.H * 0.08) / (rows - 1)) : 0.0;
        var blockW = Math.Max(0.5, (calendarArea.W - (blockGapX * (cols - 1))) / Math.Max(1, cols));
        var blockH = Math.Max(0.5, (calendarArea.H - (blockGapY * (rows - 1))) / Math.Max(1, rows));

        var isCompact3m = count == 3;
        var fallbackScale = legacySingleFontScale.HasValue && double.IsFinite(legacySingleFontScale.Value)
            ? legacySingleFontScale.Value
            : 1.0;

        var headerFontScale = Math.Clamp(
            labelConfig?.HeaderFontScale ?? fallbackScale,
            AppConstants.FontScaleMin,
            AppConstants.FontScaleMax);
        var weekdayFontScale = Math.Clamp(
            labelConfig?.WeekdayFontScale ?? fallbackScale,
            AppConstants.FontScaleMin,
            AppConstants.FontScaleMax);
        var dayFontScale = Math.Clamp(
            labelConfig?.DayFontScale ?? fallbackScale,
            AppConstants.FontScaleMin,
            AppConstants.FontScaleMax);

        var blocks = new CalendarBlockGeometry[count];
        for (var idx = 0; idx < count; idx++)
        {
            var c = idx % cols;
            var r = idx / cols;
            var bx = calendarArea.X + (c * (blockW + blockGapX));
            var by = calendarArea.Y + (r * (blockH + blockGapY));

            var headerH = Math.Min(blockH * 0.22, Math.Max(Math.Min(3.6, blockH * 0.20), blockH * 0.17));
            var weekdayH = Math.Min(blockH * 0.15, Math.Max(Math.Min(2.6, blockH * 0.13), blockH * 0.11));
            var gridY = by + headerH + weekdayH;
            var gridH = Math.Max(0.5, blockH - headerH - weekdayH);
            var colW = blockW / 7.0;
            var rowH = gridH / 6.0;

            var cellMin = Math.Min(colW, rowH);
            var baseHeader = Math.Min(headerH * 0.64, blockW * (isCompact3m ? 0.125 : 0.11));
            var baseWeekday = Math.Min(weekdayH * 0.58, colW * (isCompact3m ? 0.46 : 0.42));
            var baseDay = Math.Min(cellMin * (isCompact3m ? 0.54 : 0.48), rowH * (isCompact3m ? 0.62 : 0.56));
            var baseHoliday = Math.Min(baseDay * 0.34, rowH * 0.22);

            var headerFontSizeMm = Math.Max(
                0.5,
                Math.Min(headerH * 0.84, Math.Max(Math.Min(2.2, headerH * 0.75), baseHeader) * headerFontScale));
            var weekdayFontSizeMm = Math.Max(
                0.4,
                Math.Min(Math.Min(weekdayH * 0.80, colW * 0.64), Math.Max(Math.Min(1.5, weekdayH * 0.72), baseWeekday) * weekdayFontScale));
            var dayFontSizeMm = Math.Max(
                0.4,
                Math.Min(Math.Min(rowH * 0.80, colW * 0.70), Math.Max(Math.Min(1.6, rowH * 0.68), baseDay) * dayFontScale));
            var holidayFontSizeMm = Math.Max(
                0.3,
                Math.Min(rowH * 0.27, Math.Max(Math.Min(1.05, rowH * 0.22), baseHoliday) * dayFontScale));

            var canShowHolidayName = colW >= 6.5 && rowH >= 5.5;

            blocks[idx] = new CalendarBlockGeometry(
                Month: months[idx],
                X: bx,
                Y: by,
                W: blockW,
                H: blockH,
                HeaderCenterX: bx + (blockW / 2.0),
                HeaderCenterY: by + (headerH * 0.46),
                HeaderFontSizeMm: headerFontSizeMm,
                SeparatorY: by + (headerH * 0.92),
                WeekdayCenterY: by + headerH + (weekdayH * 0.5),
                WeekdayFontSizeMm: weekdayFontSizeMm,
                GridX: bx,
                GridY: gridY,
                GridW: blockW,
                GridH: gridH,
                ColW: colW,
                RowH: rowH,
                DayFontSizeMm: dayFontSizeMm,
                HolidayFontSizeMm: holidayFontSizeMm,
                CanShowHolidayName: canShowHolidayName);
        }

        return blocks;
    }

    public static SheetLayoutGeometry ComputeSheetLayout(
        CanvasConfig canvasConfig,
        LayoutConfig layoutConfig,
        CalendarMode mode,
        IReadOnlyList<int> months,
        LabelConfig? labelConfig = null,
        double? legacySingleFontScale = null)
    {
        var (photoFrame, calendarArea, captionRect) = ComputeSheetRegions(canvasConfig, layoutConfig);
        var blocks = ComputeCalendarBlocks(calendarArea, months, labelConfig, legacySingleFontScale);
        var photoStyle = ComputePhotoFrameStyle(photoFrame, canvasConfig, layoutConfig);
        var photoSlots = ComputePhotoSlots(photoFrame, layoutConfig.CollagePreset, canvasConfig, layoutConfig);

        return new SheetLayoutGeometry(photoFrame, photoStyle, photoSlots, captionRect, calendarArea, blocks);
    }

    public static CalendarBlockRenderModel ComputeBlockRenderModel(CalendarBlockGeometry blk, CalendarState state) =>
        ComputeBlockRenderModel(blk, state.Year, state.StartMonth, state.Label, state.Layout);

    public static CalendarBlockRenderModel ComputeBlockRenderModel(
        CalendarBlockGeometry blk,
        int baseYear,
        int startMonth,
        LabelConfig label,
        LayoutConfig layout)
    {
        var sm = Math.Clamp(startMonth, 1, 12);
        var effectiveYear = CalendarGenerator.GetEffectiveYear(baseYear, blk.Month, sm);
        var fontStack = LabelFormatter.GetFontStack(label);
        var headerAlign = label.HeaderAlign;
        var dayAlign = label.DayAlign;
        var headerAnchor = headerAlign == HorizontalTextAlign.Left ? "start" : headerAlign == HorizontalTextAlign.Right ? "end" : "middle";
        var dayAnchor = dayAlign == HorizontalTextAlign.Left ? "start" : dayAlign == HorizontalTextAlign.Right ? "end" : "middle";
        var colRatio = dayAlign == HorizontalTextAlign.Left ? 0.14 : dayAlign == HorizontalTextAlign.Right ? 0.86 : 0.5;
        var cellFitW = blk.ColW * (dayAlign == HorizontalTextAlign.Center ? 1.0 : 0.82);

        var headerText = LabelFormatter.GetMonthLabel(blk.Month, label, effectiveYear);
        var headerFitMm = blk.W * (headerAlign == HorizontalTextAlign.Center ? 1.0 : 0.94);
        var headerXMm = headerAlign == HorizontalTextAlign.Left
            ? blk.X + (blk.ColW * 0.15)
            : headerAlign == HorizontalTextAlign.Right
                ? blk.X + blk.W - (blk.ColW * 0.15)
                : blk.HeaderCenterX;

        var weekdayLabels = LabelFormatter.GetWeekdayLabels(label);
        var weekdays = new BlockWeekdayRenderItem[7];
        for (var col = 0; col < 7; col++)
        {
            var dow = label.WeekStart == WeekStart.Monday ? (col + 1) % 7 : col;
            var color = dow == 0 ? label.SundayColor : dow == 6 ? label.SaturdayColor : label.WeekdayColor;
            weekdays[col] = new BlockWeekdayRenderItem(
                Col: col,
                Text: weekdayLabels[col],
                XMm: blk.GridX + ((col + colRatio) * blk.ColW),
                YMm: blk.WeekdayCenterY,
                BaseFontSizeMm: blk.WeekdayFontSizeMm,
                MaxWidthMm: cellFitW,
                Color: color);
        }

        var rawCells = CalendarGenerator.GenerateMonthGrid(effectiveYear, blk.Month, label.WeekStart, label.ShowHolidays);
        var days = new List<BlockDayRenderItem>(31);
        for (var i = 0; i < rawCells.Length; i++)
        {
            var cell = rawCells[i];
            if (!cell.Date.HasValue)
            {
                continue;
            }

            var col = i % 7;
            var row = i / 7;
            var isHol = label.ShowHolidays && cell.IsHoliday;
            var color = isHol
                ? label.HolidayColor
                : cell.DayOfWeek == 0
                    ? label.SundayColor
                    : cell.DayOfWeek == 6
                        ? label.SaturdayColor
                        : label.WeekdayColor;
            var showHolidayName = isHol && label.ShowHolidayNames && cell.HolidayName.Length > 0 && blk.CanShowHolidayName;

            days.Add(new BlockDayRenderItem(
                Col: col,
                Row: row,
                Date: cell.Date.Value,
                Text: cell.Date.Value.ToString(),
                XMm: blk.GridX + ((col + colRatio) * blk.ColW),
                YMm: blk.GridY + ((row + (showHolidayName ? 0.36 : 0.5)) * blk.RowH),
                FontSizeMm: showHolidayName ? Math.Min(blk.DayFontSizeMm * 0.9, blk.RowH * 0.48) : blk.DayFontSizeMm,
                Color: color,
                IsHoliday: isHol,
                ShowHolidayName: showHolidayName,
                HolidayName: showHolidayName ? cell.HolidayName : string.Empty,
                HolidayYMm: blk.GridY + ((row + 0.79) * blk.RowH),
                HolidayBaseFontSizeMm: blk.HolidayFontSizeMm,
                HolidayMaxWidthMm: cellFitW));
        }

        return new CalendarBlockRenderModel(
            FontStack: fontStack,
            FontStyle: label.FontStyle,
            EffectiveYear: effectiveYear,
            HeaderAlign: headerAlign,
            DayAlign: dayAlign,
            HeaderAnchor: headerAnchor,
            DayAnchor: dayAnchor,
            Header: new BlockHeaderRenderItem(headerText, headerXMm, blk.HeaderCenterY, blk.HeaderFontSizeMm, headerFitMm, label.WeekdayColor),
            Separator: layout.ShowSeparators ? new BlockSeparatorRenderItem(blk.X, blk.SeparatorY, blk.X + blk.W) : null,
            Weekdays: weekdays,
            Days: days);
    }
}
