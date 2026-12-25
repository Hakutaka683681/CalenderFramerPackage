using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Layout;

/// <summary>
/// 表紙（カバー）シート 3 スタイルの mm 座標レイアウトとテキスト配置モデルを算出する。
/// 極小カスタム用紙では領域高さ比例の下限式でオーバーフローを防ぐ（C# 版改善 #4）。
/// </summary>
public static class CoverLayoutCalculator
{
    public const string OverlayBandFill = "rgba(15, 23, 42, 0.56)";
    public const string OverlayTextColor = "#FFFFFF";
    public const string OverlaySubtitleColor = "rgba(241, 245, 249, 0.92)";

    public static CoverLayoutGeometry Compute(
        CanvasConfig canvasConfig,
        LayoutConfig? layoutConfig,
        CoverConfig? coverConfig,
        LabelConfig? labelConfig,
        int baseYear,
        int startMonth = 1)
    {
        var effectiveLayout = layoutConfig ?? new LayoutConfig();
        var effectiveCover = coverConfig ?? new CoverConfig();
        var effectiveLabel = labelConfig ?? new LabelConfig();

        var w = canvasConfig.WidthMm;
        var h = canvasConfig.HeightMm;
        var bleed = Math.Max(0.0, canvasConfig.BleedMm);
        var margin = Math.Min(effectiveLayout.MarginMm, Math.Min(w, h) * 0.14);
        var safeInset = Math.Min(bleed + margin, Math.Min(w, h) * 0.25);
        var innerX = safeInset;
        var innerY = safeInset;
        var innerW = Math.Max(6.0, w - (innerX * 2.0));
        var innerH = Math.Max(6.0, h - (innerY * 2.0));
        var gap = Math.Clamp(Math.Min(w, h) * 0.03, 1.5, 7.0);
        var borderless = effectiveLayout.PhotoBorderless;
        var style = effectiveCover.LayoutStyle;
        var fontStyle = effectiveLabel.FontStyle;
        var fontStack = LabelFormatter.GetFontStack(effectiveLabel);

        RectMm photoFrame;
        RectMm textArea;
        CoverOverlayBandModel? overlayBand = null;
        var layoutForStyle = effectiveLayout;
        var textColor = HexColor.Normalize(effectiveCover.TextColor, "#1E293B");
        var subtitleColor = textColor;
        var accentColor = HexColor.Normalize(effectiveCover.AccentColor, "#38BDF8");

        if (style == CoverLayoutStyle.FullBleedOverlay)
        {
            photoFrame = new RectMm(0.0, 0.0, w, h);
            var bandH = Math.Min(h, Math.Max(18.0, h * 0.30));
            overlayBand = new CoverOverlayBandModel(0.0, h - bandH, w, bandH, OverlayBandFill);
            var bandTopPad = bandH * 0.10;
            var bandBottomPad = Math.Max(bleed, bandH * 0.08);
            textArea = new RectMm(
                X: innerX,
                Y: h - bandH + bandTopPad,
                W: innerW,
                H: Math.Max(6.0, bandH - bandTopPad - bandBottomPad));
            layoutForStyle = effectiveLayout.Clone();
            layoutForStyle.PhotoBorderless = true;
            layoutForStyle.PhotoRadiusMm = 0.0;
            layoutForStyle.PhotoBorderWidthMm = 0.0;
            textColor = OverlayTextColor;
            subtitleColor = OverlaySubtitleColor;
        }
        else if (style == CoverLayoutStyle.PhotoBottom)
        {
            const double pRatio = 0.64;
            if (borderless)
            {
                var pH = Math.Max(4.0, (h - innerY - gap) * pRatio);
                var tH = Math.Max(4.0, h - innerY - pH - gap);
                textArea = new RectMm(innerX, innerY, innerW, tH);
                photoFrame = new RectMm(0.0, h - pH, w, pH);
            }
            else
            {
                var pH = (innerH - gap) * pRatio;
                var tH = innerH - gap - pH;
                textArea = new RectMm(innerX, innerY, innerW, tH);
                photoFrame = new RectMm(innerX, innerY + tH + gap, innerW, pH);
            }
        }
        else
        {
            const double pRatio = 0.64;
            if (borderless)
            {
                var pH = Math.Max(4.0, (h - innerY - gap) * pRatio);
                var tH = Math.Max(4.0, h - innerY - pH - gap);
                photoFrame = new RectMm(0.0, 0.0, w, pH);
                textArea = new RectMm(innerX, pH + gap, innerW, tH);
            }
            else
            {
                var pH = (innerH - gap) * pRatio;
                var tH = innerH - gap - pH;
                photoFrame = new RectMm(innerX, innerY, innerW, pH);
                textArea = new RectMm(innerX, innerY + pH + gap, innerW, tH);
            }
        }

        var photoStyle = LayoutEngine.ComputePhotoFrameStyle(photoFrame, canvasConfig, layoutForStyle);

        var rawYear = (effectiveCover.YearText ?? string.Empty).Trim();
        var yearText = effectiveCover.ShowYear
            ? (rawYear.Length > 0 ? rawYear : CalendarGenerator.GetPeriodLabel(baseYear, startMonth))
            : string.Empty;
        var titleText = (effectiveCover.Title ?? string.Empty).Trim();
        var subtitleText = (effectiveCover.Subtitle ?? string.Empty).Trim();

        var cx = textArea.X + (textArea.W / 2.0);
        var maxTextW = textArea.W * 0.90;
        var baseMin = Math.Min(textArea.W, textArea.H);

        // C# 版改善 #4: 通常サイズでは HTML v2.0 と一致しつつ、極小用紙では領域高さ比例の下限へ縮小
        var yearMinFloor = Math.Max(0.5, Math.Min(3.2, textArea.H * 0.22));
        var titleMinFloor = Math.Max(0.6, Math.Min(3.8, textArea.H * 0.26));
        var subtitleMinFloor = Math.Max(0.4, Math.Min(2.2, textArea.H * 0.12));

        var yearFontSizeMm = Math.Max(yearMinFloor, Math.Min(Math.Min(textArea.H * 0.24, baseMin * 0.20), 18.0));
        var titleFontSizeMm = Math.Max(titleMinFloor, Math.Min(Math.Min(textArea.H * 0.30, baseMin * 0.24), 20.0));
        var subtitleFontSizeMm = Math.Max(subtitleMinFloor, Math.Min(Math.Min(textArea.H * 0.14, baseMin * 0.10), 9.0));

        var hasYear = yearText.Length > 0;
        var hasTitle = titleText.Length > 0;
        var hasSub = subtitleText.Length > 0;

        var yearY = textArea.Y + (textArea.H * (hasTitle || hasSub ? 0.28 : 0.50));
        var accentW = Math.Min(textArea.W * 0.28, 42.0);
        var accentY = textArea.Y + (textArea.H * (hasYear ? 0.48 : 0.28));
        var accentH = Math.Clamp(Math.Min(w, h) * 0.005, 0.5, 1.4);
        var titleY = textArea.Y + (textArea.H * (hasYear ? (hasSub ? 0.67 : 0.72) : (hasSub ? 0.46 : 0.55)));
        var subtitleY = textArea.Y + (textArea.H * (hasYear ? 0.87 : 0.74));

        return new CoverLayoutGeometry(
            Style: style,
            PhotoFrame: photoFrame,
            PhotoStyle: photoStyle,
            TextArea: textArea,
            OverlayBand: overlayBand,
            FontStack: fontStack,
            FontStyle: fontStyle,
            AccentColor: accentColor,
            TextColor: textColor,
            SubtitleColor: subtitleColor,
            CenterXMm: cx,
            MaxTextWMm: maxTextW,
            Year: hasYear ? new CoverTextLineModel(yearText, cx, yearY, yearFontSizeMm) : null,
            AccentLine: (hasYear || hasTitle) ? new CoverAccentLineModel(cx - (accentW / 2.0), cx + (accentW / 2.0), accentY, accentH) : null,
            Title: hasTitle ? new CoverTextLineModel(titleText, cx, titleY, titleFontSizeMm) : null,
            Subtitle: hasSub ? new CoverTextLineModel(subtitleText, cx, subtitleY, subtitleFontSizeMm) : null);
    }
}
