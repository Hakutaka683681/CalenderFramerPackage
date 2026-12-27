using System.Text.Json;
using CalenderFramer.Core.Calendar;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;
using CalenderFramer.Core.Quality;
using CalenderFramer.Core.Serialization;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Core.Tests;

/// <summary>
/// HTML v2.0 内蔵セルフテスト（Section 1〜5, 8〜14 の純粋ドメイン・レイアウト・祝日・シリアライズ領域）の完全パリティ検証。
/// </summary>
public sealed class HtmlV20ParityCoreTests
{
    private static CalendarState CreateCleanState() => CalendarState.CreateInitial();

    // =====================================================================
    // Section 1: 単位換算・既定値・プリセット日本語短縮ラベル
    // =====================================================================
    [Fact]
    public void Section01_UnitsDefaultsAndPresets_MatchHtmlV20()
    {
        Units.MmToPx(210, 300).Should().Be(2480);
        Units.MmToPx(297, 300).Should().Be(3508);
        Units.MmToPt(210).Should().BeApproximately(595.28, 0.01);

        var state = CreateCleanState();
        state.StartMonth.Should().Be(1);
        state.Cover.Enabled.Should().BeFalse();
        state.View.ShowPrintGuides.Should().BeFalse();
        state.View.SafeMarginMm.Should().Be(3.0);
        state.Canvas.BleedMm.Should().Be(0.0);
        state.Label.ShowHolidays.Should().BeTrue();
        state.Label.ShowHolidayNames.Should().BeTrue();
        state.Label.FontStyle.Should().Be(FontStyleId.Gothic);
        state.Label.HeaderFontScale.Should().Be(1.0);
        state.Label.WeekdayFontScale.Should().Be(1.0);
        state.Label.DayFontScale.Should().Be(1.0);
        state.Layout.PhotoRadiusMm.Should().Be(0.0);
        state.Layout.PhotoBorderWidthMm.Should().Be(0.0);
        state.Layout.TemplateId.Should().Be(LayoutTemplateId.PhotoTop);
        state.Layout.PhotoBorderless.Should().BeFalse();
        state.Layout.ShowSeparators.Should().BeTrue();

        CanvasPresets.All.Should().HaveCount(12);
        foreach (var preset in CanvasPresets.All.Values)
        {
            preset.ShortLabel.Should().NotBeNullOrWhiteSpace($"preset {preset.Id} must have Japanese ShortLabel");
        }
    }

    // =====================================================================
    // Section 2: CalendarGenerator（うるう年・平年・固定42セル・月曜始まり）
    // =====================================================================
    [Fact]
    public void Section02_CalendarGenerator_LeapNormal42CellsAndMondayStart()
    {
        CalendarGenerator.GetDaysInMonth(2024, 2).Should().Be(29);
        CalendarGenerator.GetDaysInMonth(2026, 2).Should().Be(28);

        var grid2024 = CalendarGenerator.GenerateMonthGrid(2024, 2, WeekStart.Sunday, includeHolidays: true);
        grid2024.Should().HaveCount(42);
        grid2024.Count(c => c.Date.HasValue).Should().Be(29);

        var grid2026 = CalendarGenerator.GenerateMonthGrid(2026, 2, WeekStart.Sunday, includeHolidays: true);
        grid2026.Should().HaveCount(42);
        grid2026.Count(c => c.Date.HasValue).Should().Be(28);

        var jan2027Mon = CalendarGenerator.GenerateMonthGrid(2027, 1, WeekStart.Monday, includeHolidays: true);
        jan2027Mon.Should().HaveCount(42);
        jan2027Mon[4].Date.Should().Be(1);
    }

    // =====================================================================
    // Section 3: LabelFormatter（和風月名・カスタム曜日回転と空文字フォールバック）
    // =====================================================================
    [Fact]
    public void Section03_LabelFormatter_TraditionalMonthsAndCustomWeekdayFallback()
    {
        var traditional = new LabelConfig { MonthFormat = MonthFormat.JaTraditional, ShowYearInHeader = false };
        LabelFormatter.GetMonthLabel(1, traditional, 2027).Should().Be("睦月");
        LabelFormatter.GetMonthLabel(12, traditional, 2027).Should().Be("師走");

        var custom = new LabelConfig
        {
            WeekStart = WeekStart.Monday,
            WeekdayFormat = WeekdayFormat.Custom,
            CustomWeekdays = ["S", "M", "", "W", "T", "F", "SA"]
        };
        var labels = LabelFormatter.GetWeekdayLabels(custom);
        labels.Should().Equal("M", "火", "W", "T", "F", "SA", "S");
    }

    // =====================================================================
    // Section 4: LayoutEngine 72 ケース総当たりマトリクス + 横長 photo-top 上下配置
    // =====================================================================
    [Fact]
    public void Section04_LayoutEngine_All72MatrixCases_SatisfyBoundsNoOverlapAndBorderlessFlush()
    {
        LayoutTemplateId[] templates =
        [
            LayoutTemplateId.PhotoTop,
            LayoutTemplateId.PhotoBottom,
            LayoutTemplateId.PhotoLeft,
            LayoutTemplateId.PhotoRight
        ];
        bool[] borderlessFlags = [false, true];
        CalendarMode[] modes = [CalendarMode.Mode1M, CalendarMode.Mode2M, CalendarMode.Mode3M];
        string[] presetIds = ["l-size", "a4", "cd-square"];
        const double eps = 0.01;

        var caseCount = 0;
        foreach (var template in templates)
        {
            foreach (var borderless in borderlessFlags)
            {
                foreach (var mode in modes)
                {
                    foreach (var presetId in presetIds)
                    {
                        var preset = CanvasPresets.GetById(presetId);
                        var canvas = new CanvasConfig
                        {
                            PresetId = preset.Id,
                            WidthMm = preset.WidthMm,
                            HeightMm = preset.HeightMm,
                            Orientation = preset.WidthMm > preset.HeightMm ? PaperOrientation.Landscape : PaperOrientation.Portrait,
                            Dpi = 300
                        };
                        var layout = new LayoutConfig
                        {
                            TemplateId = template,
                            PhotoBorderless = borderless,
                            PhotoRatio = 0.56,
                            MarginMm = 10.0
                        };
                        var label = new LabelConfig();
                        var months = CalendarGenerator.GetMonthsForSheet(mode, 0, startMonth: 1);
                        var geom = LayoutEngine.ComputeSheetLayout(canvas, layout, mode, months, label);
                        var pf = geom.PhotoFrame;
                        var ca = geom.CalendarArea;
                        var ctx = $"template={template}, borderless={borderless}, mode={mode}, preset={presetId}";

                        pf.X.Should().BeGreaterOrEqualTo(-eps, ctx);
                        pf.Y.Should().BeGreaterOrEqualTo(-eps, ctx);
                        pf.Right.Should().BeLessOrEqualTo(canvas.WidthMm + eps, ctx);
                        pf.Bottom.Should().BeLessOrEqualTo(canvas.HeightMm + eps, ctx);

                        var overlapW = Math.Max(0.0, Math.Min(pf.Right, ca.Right) - Math.Max(pf.X, ca.X));
                        var overlapH = Math.Max(0.0, Math.Min(pf.Bottom, ca.Bottom) - Math.Max(pf.Y, ca.Y));
                        (overlapW * overlapH).Should().BeLessOrEqualTo(eps, $"PhotoFrame must not overlap CalendarArea ({ctx})");

                        if (borderless)
                        {
                            switch (template)
                            {
                                case LayoutTemplateId.PhotoTop:
                                    pf.X.Should().BeApproximately(0.0, eps, ctx);
                                    pf.Y.Should().BeApproximately(0.0, eps, ctx);
                                    pf.Right.Should().BeApproximately(canvas.WidthMm, eps, ctx);
                                    break;
                                case LayoutTemplateId.PhotoBottom:
                                    pf.X.Should().BeApproximately(0.0, eps, ctx);
                                    pf.Right.Should().BeApproximately(canvas.WidthMm, eps, ctx);
                                    pf.Bottom.Should().BeApproximately(canvas.HeightMm, eps, ctx);
                                    break;
                                case LayoutTemplateId.PhotoLeft:
                                    pf.X.Should().BeApproximately(0.0, eps, ctx);
                                    pf.Y.Should().BeApproximately(0.0, eps, ctx);
                                    pf.Bottom.Should().BeApproximately(canvas.HeightMm, eps, ctx);
                                    break;
                                case LayoutTemplateId.PhotoRight:
                                    pf.Y.Should().BeApproximately(0.0, eps, ctx);
                                    pf.Right.Should().BeApproximately(canvas.WidthMm, eps, ctx);
                                    pf.Bottom.Should().BeApproximately(canvas.HeightMm, eps, ctx);
                                    break;
                            }
                        }

                        geom.Blocks.Should().HaveCount(months.Length, ctx);
                        foreach (var blk in geom.Blocks)
                        {
                            blk.X.Should().BeGreaterOrEqualTo(-eps, ctx);
                            blk.Y.Should().BeGreaterOrEqualTo(-eps, ctx);
                            (blk.X + blk.W).Should().BeLessOrEqualTo(canvas.WidthMm + eps, ctx);
                            (blk.Y + blk.H).Should().BeLessOrEqualTo(canvas.HeightMm + eps, ctx);
                        }

                        caseCount++;
                    }
                }
            }
        }

        caseCount.Should().Be(72);

        // 横長用紙でも photo-top は上下縦並びを維持する
        var landscapeCanvas = new CanvasConfig { PresetId = "a4", WidthMm = 297, HeightMm = 210, Orientation = PaperOrientation.Landscape };
        var topGeom = LayoutEngine.ComputeSheetLayout(
            landscapeCanvas,
            new LayoutConfig { TemplateId = LayoutTemplateId.PhotoTop },
            CalendarMode.Mode1M,
            [1],
            new LabelConfig());
        topGeom.PhotoFrame.Bottom.Should().BeLessOrEqualTo(topGeom.CalendarArea.Y + eps);
    }

    // =====================================================================
    // Section 5: PhotoTransformMath（Contain・実効DPI・ゼロ overflow パン）
    // =====================================================================
    [Fact]
    public void Section05_PhotoTransformMath_ContainDpiAndZeroOverflowPan()
    {
        var frame = new RectMm(0, 0, 100, 100);
        var contain = PhotoTransformMath.ComputePlacement(frame, 1600, 800, new PhotoTransform { FitMode = PhotoFitMode.Contain, Zoom = 1.0 });
        contain.OverflowX.Should().BeApproximately(0.0, 1e-9);
        contain.EffectiveDpi.Should().BeGreaterThan(0);

        var zoomed = PhotoTransformMath.ComputePlacement(frame, 1600, 800, new PhotoTransform { FitMode = PhotoFitMode.Contain, Zoom = 2.0 });
        zoomed.EffectiveDpi.Should().BeLessThan(contain.EffectiveDpi);

        var (ox, oy) = PhotoTransformMath.DeltaMmToNormalizedOffset(25.0, -30.0, 0.0, 0.0, 0.5, -0.5);
        double.IsNaN(ox).Should().BeFalse();
        double.IsNaN(oy).Should().BeFalse();
        ox.Should().Be(0.0);
        oy.Should().Be(0.0);
    }

    // =====================================================================
    // Section 8: HolidayEngine 完全検証（2027 17件・2026 GW/国民の休日・五輪特例・2028 秋分）
    // =====================================================================
    [Fact]
    public void Section08_HolidayEngine_CompleteRulesAndIncludeFlag()
    {
        var h2027 = HolidayEngine.GetHolidaysForYear(2027);
        h2027.Should().HaveCount(17);
        HolidayEngine.GetHolidayName(2027, 1, 1).Should().Be("元日");
        HolidayEngine.GetHolidayName(2027, 1, 11).Should().Be("成人の日");
        HolidayEngine.GetHolidayName(2027, 3, 21).Should().Be("春分の日");
        HolidayEngine.GetHolidayName(2027, 3, 22).Should().Be("振替休日");
        HolidayEngine.GetHolidayName(2027, 9, 20).Should().Be("敬老の日");
        HolidayEngine.GetHolidayName(2027, 9, 23).Should().Be("秋分の日");
        HolidayEngine.GetHolidayName(2027, 11, 23).Should().Be("勤労感謝の日");
        HolidayEngine.GetHolidayName(2027, 1, 4).Should().BeEmpty();

        HolidayEngine.GetHolidayName(2026, 5, 6).Should().Be("振替休日");
        HolidayEngine.GetHolidayName(2026, 9, 22).Should().Be("国民の休日");

        HolidayEngine.GetHolidayName(2020, 7, 23).Should().Be("海の日");
        HolidayEngine.GetHolidayName(2020, 7, 24).Should().Be("スポーツの日");
        HolidayEngine.GetHolidayName(2020, 8, 10).Should().Be("山の日");
        HolidayEngine.GetHolidayName(2021, 8, 9).Should().Be("振替休日");
        HolidayEngine.GetHolidayName(2028, 9, 22).Should().Be("秋分の日");

        var withHolidays = CalendarGenerator.GenerateMonthGrid(2027, 3, WeekStart.Sunday, includeHolidays: true);
        var withoutHolidays = CalendarGenerator.GenerateMonthGrid(2027, 3, WeekStart.Sunday, includeHolidays: false);
        withHolidays.Single(c => c.Date == 21).HolidayName.Should().Be("春分の日");
        withoutHolidays.Single(c => c.Date == 21).HolidayName.Should().BeEmpty();
    }

    // =====================================================================
    // Section 9: タイポグラフィ（5 書体・独立倍率・v1.5 単一 fontScale）と写真枠装飾
    // =====================================================================
    [Fact]
    public void Section09_TypographyScalesAndPhotoFrameDecoration_MatchHtmlV20()
    {
        FontStylePresets.All.Should().HaveCount(5);
        EnumWireExtensions.ParseFontStyleId("unknown-font", FontStyleId.Gothic).Should().Be(FontStyleId.Gothic);
        foreach (var preset in FontStylePresets.All.Values)
        {
            LabelFormatter.GetFontStack(new LabelConfig { FontStyle = preset.Id }).Should().NotBeNullOrWhiteSpace();
        }

        // 独立倍率の単調増加と相互非干渉
        var canvas = new CanvasConfig { WidthMm = 210, HeightMm = 297 };
        var layout = new LayoutConfig();
        var stateBase = CreateCleanState();
        var stateH = CreateCleanState();
        stateH.Label.HeaderFontScale = 1.3;
        var stateW = CreateCleanState();
        stateW.Label.WeekdayFontScale = 1.3;
        var stateD = CreateCleanState();
        stateD.Label.DayFontScale = 1.3;

        var mBase = LayoutEngine.ComputeBlockRenderModel(
            LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [1], stateBase.Label).Blocks[0],
            stateBase);
        var mH = LayoutEngine.ComputeBlockRenderModel(
            LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [1], stateH.Label).Blocks[0],
            stateH);
        var mW = LayoutEngine.ComputeBlockRenderModel(
            LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [1], stateW.Label).Blocks[0],
            stateW);
        var mD = LayoutEngine.ComputeBlockRenderModel(
            LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [1], stateD.Label).Blocks[0],
            stateD);

        mH.Header.BaseFontSizeMm.Should().BeGreaterThan(mBase.Header.BaseFontSizeMm);
        mH.Weekdays[0].BaseFontSizeMm.Should().BeApproximately(mBase.Weekdays[0].BaseFontSizeMm, 1e-6);
        mH.Days[0].FontSizeMm.Should().BeApproximately(mBase.Days[0].FontSizeMm, 1e-6);

        mW.Weekdays[0].BaseFontSizeMm.Should().BeGreaterThan(mBase.Weekdays[0].BaseFontSizeMm);
        mW.Header.BaseFontSizeMm.Should().BeApproximately(mBase.Header.BaseFontSizeMm, 1e-6);
        mW.Days[0].FontSizeMm.Should().BeApproximately(mBase.Days[0].FontSizeMm, 1e-6);

        mD.Days[0].FontSizeMm.Should().BeGreaterThan(mBase.Days[0].FontSizeMm);
        mD.Header.BaseFontSizeMm.Should().BeApproximately(mBase.Header.BaseFontSizeMm, 1e-6);
        mD.Weekdays[0].BaseFontSizeMm.Should().BeApproximately(mBase.Weekdays[0].BaseFontSizeMm, 1e-6);

        // v1.5 単一 fontScale フォールバック
        const string legacyJson = """{"app":"CalenderFramer","schemaVersion":1,"data":{"label":{"fontScale":1.25}}}""";
        var parsedLegacy = ProjectSerializer.ParseSettingsJson(legacyJson);
        parsedLegacy.Label.HeaderFontScale.Should().BeApproximately(1.25, 1e-6);
        parsedLegacy.Label.WeekdayFontScale.Should().BeApproximately(1.25, 1e-6);
        parsedLegacy.Label.DayFontScale.Should().BeApproximately(1.25, 1e-6);

        // フチあり: 4 隅角丸 + 全周枠線
        var borderedLayout = new LayoutConfig { PhotoBorderless = false, PhotoRadiusMm = 6, PhotoBorderWidthMm = 1.5 };
        var borderedGeom = LayoutEngine.ComputeSheetLayout(canvas, borderedLayout, CalendarMode.Mode1M, [1], new LabelConfig());
        var borderedStyle = LayoutEngine.ComputePhotoFrameStyle(borderedGeom.PhotoFrame, canvas, borderedLayout);
        borderedStyle.IsFullBorder.Should().BeTrue();
        borderedStyle.Radii.TopLeft.Should().Be(6);
        borderedStyle.Radii.TopRight.Should().Be(6);
        borderedStyle.Radii.BottomRight.Should().Be(6);
        borderedStyle.Radii.BottomLeft.Should().Be(6);

        // フチなし 4 方向: 外周角丸抑止 + 内側 1 辺のみ枠線有効
        var expectedInner = new[]
        {
            (LayoutTemplateId.PhotoTop, Top: false, Right: false, Bottom: true, Left: false),
            (LayoutTemplateId.PhotoBottom, Top: true, Right: false, Bottom: false, Left: false),
            (LayoutTemplateId.PhotoLeft, Top: false, Right: true, Bottom: false, Left: false),
            (LayoutTemplateId.PhotoRight, Top: false, Right: false, Bottom: false, Left: true)
        };
        foreach (var (tpl, top, right, bottom, left) in expectedInner)
        {
            var blLayout = new LayoutConfig { TemplateId = tpl, PhotoBorderless = true, PhotoRadiusMm = 6, PhotoBorderWidthMm = 1.5 };
            var blGeom = LayoutEngine.ComputeSheetLayout(canvas, blLayout, CalendarMode.Mode1M, [1], new LabelConfig());
            var blStyle = LayoutEngine.ComputePhotoFrameStyle(blGeom.PhotoFrame, canvas, blLayout);
            blStyle.IsFullBorder.Should().BeFalse($"{tpl}");
            blStyle.MaxRadiusMm.Should().Be(0.0, $"{tpl}");
            blStyle.Edges.Top.Should().Be(top, $"{tpl}");
            blStyle.Edges.Right.Should().Be(right, $"{tpl}");
            blStyle.Edges.Bottom.Should().Be(bottom, $"{tpl}");
            blStyle.Edges.Left.Should().Be(left, $"{tpl}");
        }
    }

    // =====================================================================
    // Section 10: PrintGuidesCalculator & QualityChecker
    // =====================================================================
    [Fact]
    public void Section10_PrintGuidesAndQualityChecker_MatchHtmlV20()
    {
        var g0 = PrintGuidesCalculator.Compute(new CanvasConfig { WidthMm = 210, HeightMm = 297, BleedMm = 0 }, new ViewConfig { SafeMarginMm = 3 });
        g0.TrimRect.Should().Be(new RectMm(0, 0, 210, 297));
        g0.SafeRect.Should().Be(new RectMm(3, 3, 204, 291));
        g0.TrimMarks.Should().HaveCount(8);

        var g3 = PrintGuidesCalculator.Compute(new CanvasConfig { WidthMm = 216, HeightMm = 303, BleedMm = 3 }, new ViewConfig { SafeMarginMm = 5 });
        g3.TrimRect.Should().Be(new RectMm(3, 3, 210, 297));
        g3.SafeRect.Should().Be(new RectMm(8, 8, 200, 287));
        g3.TrimMarks.Should().HaveCount(8);

        var state = CreateCleanState();
        state.PhotoAssets["hi"] = new PhotoAssetMeta("hi", "hi.jpg", 4000, 3000, null);
        state.PhotoAssets["mid"] = new PhotoAssetMeta("mid", "mid.jpg", 1500, 1100, null);
        state.PhotoAssets["lo"] = new PhotoAssetMeta("lo", "lo.jpg", 400, 300, null);
        state.Sheets[0].Slots[0] = new PhotoSlot("hi", PhotoTransform.Default);
        state.Sheets[1].Slots[0] = new PhotoSlot("mid", PhotoTransform.Default);
        state.Sheets[2].Slots[0] = new PhotoSlot("lo", PhotoTransform.Default);

        var report = QualityChecker.AnalyzeSheets(state, ExportScope.All);
        report.Items[0].Code.Should().Be(QualityIssueCode.Ok);
        report.Items[1].Code.Should().Be(QualityIssueCode.LowDpiWarn);
        report.Items[2].Code.Should().Be(QualityIssueCode.LowDpiDanger);
        report.Items[3].Code.Should().Be(QualityIssueCode.NoPhoto);
    }

    // =====================================================================
    // Section 11: 任意開始月年またぎ & 表紙レイアウト 6 通り
    // =====================================================================
    [Fact]
    public void Section11_StartMonthRolloverAndAll6CoverLayouts()
    {
        CalendarGenerator.GetEffectiveYear(2027, 4, 4).Should().Be(2027);
        CalendarGenerator.GetEffectiveYear(2027, 3, 4).Should().Be(2028);
        CalendarGenerator.GetPeriodLabel(2027, 4).Should().Be("2027 - 2028");
        CalendarGenerator.GetMonthsForSheet(CalendarMode.Mode3M, 3, 4).Should().Equal(1, 2, 3);

        CalendarGenerator.GetDaysInMonth(2028, 2).Should().Be(29);
        HolidayEngine.GetHolidayName(2028, 3, 20).Should().Be("春分の日");
        LabelFormatter.GetSheetShortTitle([2], new LabelConfig { ShowYearInHeader = true }, 2027, 4).Should().Contain("2028");

        var canvas = new CanvasConfig { WidthMm = 210, HeightMm = 297, BleedMm = 0 };
        CoverLayoutStyle[] styles = [CoverLayoutStyle.PhotoTop, CoverLayoutStyle.PhotoBottom, CoverLayoutStyle.FullBleedOverlay];
        foreach (var style in styles)
        {
            foreach (var borderless in new[] { false, true })
            {
                var cover = new CoverConfig { Enabled = true, LayoutStyle = style, Title = "Test Cover", Subtitle = "2027", ShowYear = true };
                var geom = CoverLayoutCalculator.Compute(canvas, new LayoutConfig { PhotoBorderless = borderless }, cover, new LabelConfig(), 2027, 4);
                geom.PhotoFrame.X.Should().BeGreaterOrEqualTo(-0.01);
                geom.PhotoFrame.Y.Should().BeGreaterOrEqualTo(-0.01);
                geom.PhotoFrame.Right.Should().BeLessOrEqualTo(canvas.WidthMm + 0.01);
                geom.PhotoFrame.Bottom.Should().BeLessOrEqualTo(canvas.HeightMm + 0.01);
                if (style == CoverLayoutStyle.FullBleedOverlay)
                {
                    geom.OverlayBand.Should().NotBeNull();
                    geom.PhotoFrame.Should().Be(new RectMm(0, 0, canvas.WidthMm, canvas.HeightMm));
                }
            }
        }
    }

    // =====================================================================
    // Section 12: HTML v2.0 ゴールデン JSON 双方向往復 & 境界クランプ & 拒否
    // =====================================================================
    [Fact]
    public void Section12_ProjectSerializer_HtmlV20GoldenRoundTripClampAndReject()
    {
        const string htmlV20Json = """
        {
          "app": "CalenderFramer",
          "schemaVersion": 2,
          "appVersion": "2.0",
          "kind": "settings",
          "exportedAt": "2026-12-27T00:00:00.000Z",
          "futureRootField": "ignored",
          "data": {
            "year": 2028,
            "startMonth": 4,
            "mode": "2m",
            "futureDataField": 123,
            "canvas": {
              "presetId": "print-a4-bleed",
              "widthMm": 216,
              "heightMm": 303,
              "orientation": "portrait",
              "dpi": 350,
              "displayUnit": "px",
              "backgroundColor": "#FAF8F5",
              "bleedMm": 3
            },
            "label": {
              "weekStart": "monday",
              "weekdayFormat": "en-upper",
              "customWeekdays": ["日","月","火","水","木","金","土"],
              "monthFormat": "ja-traditional",
              "customMonths": ["1月","2月","3月","4月","5月","6月","7月","8月","9月","10月","11月","12月"],
              "showYearInHeader": true,
              "showHolidays": true,
              "showHolidayNames": false,
              "fontStyle": "mincho",
              "headerFontScale": 1.2,
              "weekdayFontScale": 0.9,
              "dayFontScale": 1.1,
              "headerAlign": "left",
              "dayAlign": "right",
              "holidayColor": "#E11D48",
              "sundayColor": "#DC2626",
              "saturdayColor": "#0284C7",
              "weekdayColor": "#0F172A"
            },
            "layout": {
              "templateId": "photo-left",
              "photoBorderless": true,
              "photoRatio": 0.62,
              "marginMm": 14,
              "showSeparators": false,
              "photoRadiusMm": 4,
              "photoBorderWidthMm": 1.5,
              "photoBorderColor": "#334155",
              "collagePreset": "grid-3",
              "showPhotoCaption": true,
              "autoCaptionFromExif": false,
              "captionAlign": "center"
            },
            "cover": {
              "enabled": true,
              "showYear": true,
              "yearText": "2028–2029",
              "title": "旅の記録",
              "subtitle": "Memories",
              "layoutStyle": "full-bleed-overlay",
              "textColor": "#F8FAFC",
              "accentColor": "#0EA5E9"
            }
          }
        }
        """;

        var parsed1 = ProjectSerializer.ParseSettingsJson(htmlV20Json);
        var state = CreateCleanState();
        state.Year = parsed1.Year;
        state.StartMonth = parsed1.StartMonth;
        state.Mode = parsed1.Mode;
        state.Canvas = parsed1.Canvas;
        state.Label = parsed1.Label;
        state.Layout = parsed1.Layout;
        state.Cover = parsed1.Cover;

        var exported = ProjectSerializer.ExportSettingsJson(state);
        exported.Should().Contain("\"schemaVersion\": 2");
        exported.Should().NotContain("photoId");
        exported.Should().NotContain("photoAssets");
        exported.Should().NotContain("photoTransform");

        var parsed2 = ProjectSerializer.ParseSettingsJson(exported);
        parsed2.Year.Should().Be(2028);
        parsed2.StartMonth.Should().Be(4);
        parsed2.Mode.Should().Be(CalendarMode.Mode2M);
        parsed2.Canvas.Should().BeEquivalentTo(parsed1.Canvas);
        parsed2.Label.Should().BeEquivalentTo(parsed1.Label);
        parsed2.Layout.Should().BeEquivalentTo(parsed1.Layout);
        parsed2.Cover.Should().BeEquivalentTo(parsed1.Cover);

        // 不正 JSON / 他アプリ JSON 拒否
        Action invalidJson = () => ProjectSerializer.ParseSettingsJson("{broken");
        invalidJson.Should().Throw<FormatException>();
        Action foreignApp = () => ProjectSerializer.ParseSettingsJson("""{"app":"OtherApp","data":{"canvas":{}}}""");
        foreignApp.Should().Throw<FormatException>();

        // 境界クランプ
        const string outOfBounds = """
        {
          "app": "CalenderFramer",
          "schemaVersion": 2,
          "data": {
            "startMonth": 99,
            "canvas": { "widthMm": 5, "heightMm": 5000, "dpi": 999 }
          }
        }
        """;
        var clamped = ProjectSerializer.ParseSettingsJson(outOfBounds);
        clamped.Canvas.WidthMm.Should().Be(20);
        clamped.Canvas.HeightMm.Should().Be(1000);
        clamped.Canvas.Dpi.Should().Be(300);
        clamped.StartMonth.Should().Be(12);
    }

    // =====================================================================
    // Section 13: 塗りたし 4 プリセット・90°/270°回転・CSS フィルタ・5 コラージュ×2 フチ有無
    // =====================================================================
    [Fact]
    public void Section13_BleedPresetsRotationFilterAndAll10CollageCases()
    {
        foreach (var id in new[] { "print-a4-bleed", "print-a3-bleed", "print-postcard-bleed", "print-cd-bleed" })
        {
            var preset = CanvasPresets.GetById(id);
            preset.Id.Should().Be(id);
            preset.BleedMm.Should().Be(3.0);
        }

        var frame = new RectMm(0, 0, 100, 100);
        var p0 = PhotoTransformMath.ComputePlacement(frame, 1600, 800, new PhotoTransform { RotationDeg = 0 });
        var p90 = PhotoTransformMath.ComputePlacement(frame, 1600, 800, new PhotoTransform { RotationDeg = 90 });
        var p270 = PhotoTransformMath.ComputePlacement(frame, 1600, 800, new PhotoTransform { RotationDeg = 270 });
        p90.DrawnW.Should().BeApproximately(p0.DrawnH, 1e-6);
        p90.DrawnH.Should().BeApproximately(p0.DrawnW, 1e-6);
        p270.EffectiveDpi.Should().Be(p90.EffectiveDpi);

        PhotoTransformMath.BuildCssFilter(PhotoTransform.Default).Should().Be("none");
        PhotoTransformMath.BuildCssFilter(new PhotoTransform { Brightness = 1.2, Contrast = 0.85, Saturation = 1.5 })
            .Should().Be("brightness(1.20) contrast(0.85) saturate(1.50)");

        CollagePresetId[] collages =
        [
            CollagePresetId.Single,
            CollagePresetId.Grid2H,
            CollagePresetId.Grid2V,
            CollagePresetId.Grid3,
            CollagePresetId.Grid4
        ];
        var canvas = new CanvasConfig { WidthMm = 210, HeightMm = 297 };
        foreach (var collage in collages)
        {
            foreach (var borderless in new[] { false, true })
            {
                var layout = new LayoutConfig
                {
                    CollagePreset = collage,
                    PhotoBorderless = borderless,
                    ShowPhotoCaption = true
                };
                var geom = LayoutEngine.ComputeSheetLayout(canvas, layout, CalendarMode.Mode1M, [1], new LabelConfig());
                var expectedCount = CollagePresets.GetById(collage).SlotCount;
                geom.PhotoSlots.Should().HaveCount(expectedCount);
                geom.CaptionRect.Should().NotBeNull();
                foreach (var slot in geom.PhotoSlots)
                {
                    slot.Frame.X.Should().BeGreaterOrEqualTo(-0.01);
                    slot.Frame.Y.Should().BeGreaterOrEqualTo(-0.01);
                    slot.Frame.Right.Should().BeLessOrEqualTo(canvas.WidthMm + 0.01);
                    slot.Frame.Bottom.Should().BeLessOrEqualTo(geom.CaptionRect!.Y + 0.01);
                }
            }
        }
    }

    // =====================================================================
    // Section 14: v2.0 回帰 BUG-10 / v1->v2 移行 / BUG-04 / BUG-07・08 (32 極端サイズ)
    // =====================================================================
    [Fact]
    public void Section14_Regressions_HexColor_V1Migration_CoverBleed_And32ExtremeSizes()
    {
        // BUG-10: HexColor.Normalize (# prefix required; invalid strings strictly fall back)
        HexColor.Normalize("#abc", "#000000").Should().Be("#AABBCC");
        HexColor.Normalize("#1a2b3c", "#000000").Should().Be("#1A2B3C");
        HexColor.Normalize("1a2b3c", "#000000").Should().Be("#000000");
        HexColor.Normalize("invalid", "#123456").Should().Be("#123456");

        // v1 -> v2 マイグレーション
        const string v1Assignments = """
        [
          {
            "photoId": "p0",
            "photoTransform": { "fitMode": "contain", "zoom": 1.5, "rotationDeg": 90 },
            "extraSlots": [
              { "photoId": "p1", "photoTransform": { "fitMode": "cover", "zoom": 1.2 } }
            ],
            "caption": "migrated"
          }
        ]
        """;
        var migrated = ProjectSerializer.MigrateSnapshotAssignmentsJson(v1Assignments, new HashSet<string> { "p0", "p1" });
        migrated.Should().NotBeNull().And.HaveCount(1);
        migrated![0].Slots.Should().HaveCount(4);
        migrated[0].Slots[0].PhotoId.Should().Be("p0");
        migrated[0].Slots[0].PhotoTransform.RotationDeg.Should().Be(90);
        migrated[0].Slots[1].PhotoId.Should().Be("p1");
        migrated[0].Slots[2].PhotoId.Should().BeNull();
        migrated[0].Caption.Should().Be("migrated");

        // BUG-04: 表紙 bleedMm インセット
        var coverNoBleed = CoverLayoutCalculator.Compute(
            new CanvasConfig { WidthMm = 210, HeightMm = 297, BleedMm = 0 },
            new LayoutConfig { MarginMm = 10 },
            new CoverConfig { Enabled = true, LayoutStyle = CoverLayoutStyle.PhotoTop },
            new LabelConfig(),
            2027);
        var coverBleed = CoverLayoutCalculator.Compute(
            new CanvasConfig { WidthMm = 216, HeightMm = 303, BleedMm = 3 },
            new LayoutConfig { MarginMm = 10 },
            new CoverConfig { Enabled = true, LayoutStyle = CoverLayoutStyle.PhotoTop },
            new LabelConfig(),
            2027);
        coverBleed.PhotoFrame.X.Should().BeGreaterThan(coverNoBleed.PhotoFrame.X);

        // BUG-07 / BUG-08: 極小・極端用紙 32 ケース総当たり
        (double W, double H)[] extremeSizes = [(20, 20), (1000, 20), (20, 1000), (35, 45)];
        CalendarMode[] extremeModes = [CalendarMode.Mode1M, CalendarMode.Mode3M];
        LayoutTemplateId[] extremeTemplates =
        [
            LayoutTemplateId.PhotoTop,
            LayoutTemplateId.PhotoBottom,
            LayoutTemplateId.PhotoLeft,
            LayoutTemplateId.PhotoRight
        ];

        var extremeCount = 0;
        foreach (var (w, h) in extremeSizes)
        {
            foreach (var mode in extremeModes)
            {
                foreach (var tpl in extremeTemplates)
                {
                    var canvas = new CanvasConfig { PresetId = "custom", WidthMm = w, HeightMm = h, Dpi = 300 };
                    var layout = new LayoutConfig { TemplateId = tpl, ShowPhotoCaption = true, MarginMm = 10 };
                    var months = CalendarGenerator.GetMonthsForSheet(mode, 0, 1);
                    var geom = LayoutEngine.ComputeSheetLayout(canvas, layout, mode, months, new LabelConfig());
                    var ctx = $"{w}x{h} {mode} {tpl}";

                    foreach (var blk in geom.Blocks)
                    {
                        blk.X.Should().BeGreaterOrEqualTo(-0.05, ctx);
                        blk.Y.Should().BeGreaterOrEqualTo(-0.05, ctx);
                        (blk.X + blk.W).Should().BeLessOrEqualTo(w + 0.05, ctx);
                        (blk.Y + blk.H).Should().BeLessOrEqualTo(h + 0.05, ctx);
                    }

                    if (geom.CaptionRect is not null)
                    {
                        var cap = geom.CaptionRect;
                        var ovW = Math.Max(0.0, Math.Min(cap.X + cap.W, geom.PhotoFrame.Right) - Math.Max(cap.X, geom.PhotoFrame.X));
                        var ovH = Math.Max(0.0, Math.Min(cap.Y + cap.H, geom.PhotoFrame.Bottom) - Math.Max(cap.Y, geom.PhotoFrame.Y));
                        (ovW * ovH).Should().BeLessOrEqualTo(0.05, $"caption must not overlap photo frame ({ctx})");
                    }

                    var coverGeom = CoverLayoutCalculator.Compute(canvas, layout, new CoverConfig { Enabled = true, Title = "T", Subtitle = "S" }, new LabelConfig(), 2027);
                    coverGeom.Title!.BaseFontSizeMm.Should().BeGreaterThan(0.0, ctx);
                    coverGeom.Subtitle!.BaseFontSizeMm.Should().BeGreaterThan(0.0, ctx);

                    extremeCount++;
                }
            }
        }

        extremeCount.Should().Be(32);
    }
}
