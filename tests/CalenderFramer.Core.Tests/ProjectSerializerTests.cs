using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;
using CalenderFramer.Core.Serialization;
using FluentAssertions;
using Xunit;

namespace CalenderFramer.Core.Tests;

public class ProjectSerializerTests
{
    [Fact]
    public void ExportAndParseSettingsJson_RoundTripsWithoutPhotoDataOrJapaneseEscaping()
    {
        var state = CalendarState.CreateInitial();
        state.Year = 2028;
        state.StartMonth = 4;
        state.Canvas.PresetId = "postcard";
        state.Canvas.WidthMm = 100;
        state.Canvas.HeightMm = 148;
        state.Label.MonthFormat = MonthFormat.JaTraditional;
        state.Label.HeaderFontScale = 1.2;
        state.Cover.Enabled = true;
        state.Cover.Title = "日本の四季カレンダー";
        state.Cover.PhotoId = "secret-photo-id";

        var json = ProjectSerializer.ExportSettingsJson(state);

        json.Should().Contain("\"schemaVersion\": 2");
        json.Should().Contain("日本の四季カレンダー");
        json.Should().NotContain("\"photoId\"");
        json.Should().NotContain("\"photoAssets\"");
        json.Should().NotContain("secret-photo-id");

        var parsed = ProjectSerializer.ParseSettingsJson(json);
        parsed.Year.Should().Be(2028);
        parsed.StartMonth.Should().Be(4);
        parsed.Canvas.PresetId.Should().Be("postcard");
        parsed.Canvas.WidthMm.Should().Be(100);
        parsed.Canvas.HeightMm.Should().Be(148);
        parsed.Label.MonthFormat.Should().Be(MonthFormat.JaTraditional);
        parsed.Label.HeaderFontScale.Should().Be(1.2);
        parsed.Cover.Enabled.Should().BeTrue();
        parsed.Cover.Title.Should().Be("日本の四季カレンダー");
        parsed.Cover.PhotoId.Should().BeNull();
    }

    [Fact]
    public void ParseSettingsJson_ReadsHtmlV2LiteralEnvelope()
    {
        const string htmlV2Json = """
            {
              "app": "CalenderFramer",
              "schemaVersion": 2,
              "appVersion": "2.0",
              "kind": "settings",
              "exportedAt": "2026-12-25T11:30:00.000Z",
              "data": {
                "year": 2027,
                "startMonth": 4,
                "mode": "2m",
                "canvas": {
                  "presetId": "print-a4-bleed",
                  "widthMm": 216,
                  "heightMm": 303,
                  "orientation": "portrait",
                  "dpi": 350,
                  "displayUnit": "px",
                  "backgroundColor": "#faf",
                  "bleedMm": 3
                },
                "label": {
                  "weekStart": "monday",
                  "weekdayFormat": "en-short",
                  "customWeekdays": ["日", "月", "火", "水", "木", "金", "土"],
                  "monthFormat": "ja-traditional",
                  "customMonths": ["睦月", "如月", "弥生", "卯月", "皐月", "水無月", "文月", "葉月", "長月", "神無月", "霜月", "師走"],
                  "showYearInHeader": false,
                  "showHolidays": true,
                  "showHolidayNames": false,
                  "fontStyle": "mincho",
                  "headerFontScale": 1.15,
                  "weekdayFontScale": 0.9,
                  "dayFontScale": 1.05,
                  "headerAlign": "left",
                  "dayAlign": "right",
                  "holidayColor": "#b91c1c",
                  "sundayColor": "#b91c1c",
                  "saturdayColor": "#1d4ed8",
                  "weekdayColor": "#1e293b"
                },
                "layout": {
                  "templateId": "photo-right",
                  "photoBorderless": true,
                  "photoRatio": 0.62,
                  "marginMm": 12,
                  "showSeparators": false,
                  "photoRadiusMm": 4,
                  "photoBorderWidthMm": 0.5,
                  "photoBorderColor": "#94a3b8",
                  "collagePreset": "grid-4",
                  "showPhotoCaption": true,
                  "autoCaptionFromExif": false,
                  "captionAlign": "center"
                },
                "cover": {
                  "enabled": true,
                  "showYear": true,
                  "yearText": "2027-28",
                  "title": "",
                  "subtitle": "Selected Works",
                  "layoutStyle": "full-bleed-overlay",
                  "textColor": "#f8fafc",
                  "accentColor": "#38bdf8"
                }
              }
            }
            """;

        var parsed = ProjectSerializer.ParseSettingsJson(htmlV2Json);
        parsed.Mode.Should().Be(CalendarMode.Mode2M);
        parsed.StartMonth.Should().Be(4);
        parsed.Canvas.PresetId.Should().Be("print-a4-bleed");
        parsed.Canvas.BleedMm.Should().Be(3);
        parsed.Canvas.Dpi.Should().Be(350);
        parsed.Canvas.DisplayUnit.Should().Be(DisplayUnit.Px);
        parsed.Canvas.BackgroundColor.Should().Be("#FFAAFF");
        parsed.Label.WeekStart.Should().Be(WeekStart.Monday);
        parsed.Label.FontStyle.Should().Be(FontStyleId.Mincho);
        parsed.Label.ShowYearInHeader.Should().BeFalse();
        parsed.Label.ShowHolidayNames.Should().BeFalse();
        parsed.Layout.TemplateId.Should().Be(LayoutTemplateId.PhotoRight);
        parsed.Layout.CollagePreset.Should().Be(CollagePresetId.Grid4);
        parsed.Layout.ShowPhotoCaption.Should().BeTrue();
        parsed.Layout.AutoCaptionFromExif.Should().BeFalse();
        parsed.Layout.CaptionAlign.Should().Be(HorizontalTextAlign.Center);
        parsed.Cover.Title.Should().BeEmpty();
        parsed.Cover.LayoutStyle.Should().Be(CoverLayoutStyle.FullBleedOverlay);
    }

    [Fact]
    public void ParseSettingsJson_RejectsInvalidForeignAndEmptyJson()
    {
        Action bad = () => ProjectSerializer.ParseSettingsJson("{not-json");
        bad.Should().Throw<FormatException>();

        Action foreign = () => ProjectSerializer.ParseSettingsJson("{\"app\":\"OtherApp\",\"canvas\":{}}");
        foreign.Should().Throw<FormatException>();

        Action empty = () => ProjectSerializer.ParseSettingsJson("{\"app\":\"CalenderFramer\",\"data\":{}}");
        empty.Should().Throw<FormatException>();
    }

    [Fact]
    public void ParseSettingsJson_ClampsBoundsMigratesLegacyFontScaleAndIgnoresUnknownFields()
    {
        const string legacyJson = """
            {
              "year": 2027,
              "startMonth": 99,
              "canvas": { "widthMm": 5, "heightMm": 5000, "dpi": 999 },
              "label": { "fontScale": 1.25 },
              "photoSlots": [{ "slotId": "future-1" }],
              "filters": { "brightness": 1.1 }
            }
            """;

        var migrated = ProjectSerializer.ParseSettingsJson(legacyJson);
        migrated.StartMonth.Should().Be(12);
        migrated.Canvas.WidthMm.Should().Be(AppConstants.MinMm);
        migrated.Canvas.HeightMm.Should().Be(AppConstants.MaxMm);
        migrated.Canvas.Dpi.Should().Be(300);
        migrated.Label.HeaderFontScale.Should().Be(1.25);
        migrated.Label.WeekdayFontScale.Should().Be(1.25);
        migrated.Label.DayFontScale.Should().Be(1.25);
    }

    [Fact]
    public void MigrateSnapshotAssignmentsJson_MigratesV1ToV2AndFiltersValidIds()
    {
        const string v1Array = """
            [
              {
                "photoId": "p0",
                "photoTransform": { "fitMode": "contain", "zoom": 1.5, "offsetX": 0.1, "offsetY": -0.1 },
                "extraSlots": [
                  { "photoId": "p1", "photoTransform": { "rotationDeg": 90, "saturation": 0 } },
                  { "photoId": "missing-id", "photoTransform": {} }
                ],
                "caption": "移行テスト"
              }
            ]
            """;

        var validIds = new HashSet<string>(StringComparer.Ordinal) { "p0", "p1" };
        var migrated = ProjectSerializer.MigrateSnapshotAssignmentsJson(v1Array, validIds);

        migrated.Should().NotBeNull().And.HaveCount(1);
        migrated![0].Slots.Should().HaveCount(AppConstants.MaxCollageSlots);
        migrated[0].Slots[0].PhotoId.Should().Be("p0");
        migrated[0].Slots[0].PhotoTransform.FitMode.Should().Be(PhotoFitMode.Contain);
        migrated[0].Slots[1].PhotoId.Should().Be("p1");
        migrated[0].Slots[1].PhotoTransform.RotationDeg.Should().Be(90);
        migrated[0].Slots[1].PhotoTransform.Saturation.Should().Be(0.0);
        migrated[0].Slots[2].PhotoId.Should().BeNull();
        migrated[0].Caption.Should().Be("移行テスト");
    }
}
