using System.Text.Encodings.Web;
using System.Text.Json;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Layout;
using CalenderFramer.Core.Models;

namespace CalenderFramer.Core.Serialization;

/// <summary>
/// HTML v2.0 と双方向互換な設定 JSON (schemaVersion: 2) の書き出し・読込・正規化・v1->v2 割当移行を行う。
/// </summary>
public static class ProjectSerializer
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static CalendarTemplateData ExtractTemplatePayload(CalendarState state)
    {
        var cover = state.Cover ?? new CoverConfig();
        return new CalendarTemplateData(
            Mode: state.Mode,
            Canvas: state.Canvas.Clone(),
            Label: state.Label.Clone(),
            Layout: state.Layout.Clone(),
            Cover: new CoverConfig
            {
                Enabled = cover.Enabled,
                ShowYear = cover.ShowYear,
                YearText = cover.YearText ?? string.Empty,
                Title = cover.Title ?? string.Empty,
                Subtitle = cover.Subtitle ?? string.Empty,
                LayoutStyle = cover.LayoutStyle,
                TextColor = HexColor.Normalize(cover.TextColor, "#1E293B"),
                AccentColor = HexColor.Normalize(cover.AccentColor, "#38BDF8"),
                PhotoId = null,
                PhotoTransform = PhotoTransform.Default
            });
    }

    public static string ExportSettingsJson(CalendarState state, DateTimeOffset? exportedAtUtc = null)
    {
        var envelope = SettingsEnvelope.FromState(state, exportedAtUtc);
        return JsonSerializer.Serialize(envelope, JsonOptions);
    }

    public static NormalizedSettingsData ParseSettingsJson(string jsonText)
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(jsonText);
        }
        catch (JsonException)
        {
            throw new FormatException("JSONファイルの形式が正しくありません。");
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("設定データが空または不正です。");
            }

            if (root.TryGetProperty("app", out var appProp) && appProp.ValueKind == JsonValueKind.String)
            {
                var appName = appProp.GetString();
                if (!string.IsNullOrEmpty(appName) && !string.Equals(appName, AppConstants.AppName, StringComparison.Ordinal))
                {
                    throw new FormatException("CalenderFramer 用の設定ファイルではありません。");
                }
            }

            var rawData = root.TryGetProperty("data", out var dataProp) && dataProp.ValueKind == JsonValueKind.Object
                ? dataProp
                : root;

            var hasCanvas = rawData.TryGetProperty("canvas", out var cp) && cp.ValueKind == JsonValueKind.Object;
            var hasLabel = rawData.TryGetProperty("label", out var lp) && lp.ValueKind == JsonValueKind.Object;
            var hasLayout = rawData.TryGetProperty("layout", out var yp) && yp.ValueKind == JsonValueKind.Object;

            if (!hasCanvas && !hasLabel && !hasLayout)
            {
                throw new FormatException("有効なキャンバス・表記・レイアウト設定が含まれていません。");
            }

            return NormalizeSettingsData(rawData);
        }
    }

    public static NormalizedSettingsData NormalizeSettingsData(
        CalendarTemplateData data,
        int year = 2027,
        int startMonth = 1)
    {
        var baseState = CalendarState.CreateInitial();
        var clampedYear = Math.Clamp(year, AppConstants.SerializerYearMin, AppConstants.SerializerYearMax);
        var clampedStartMonth = Math.Clamp(startMonth, 1, 12);

        var c = data.Canvas;
        var presetId = CanvasPresets.All.ContainsKey(c.PresetId) ? c.PresetId : "custom";
        var widthMm = Units.ClampMm(c.WidthMm > 0 ? c.WidthMm : baseState.Canvas.WidthMm);
        var heightMm = Units.ClampMm(c.HeightMm > 0 ? c.HeightMm : baseState.Canvas.HeightMm);
        var dpi = AppConstants.DpiOptions.Contains(c.Dpi) ? c.Dpi : baseState.Canvas.Dpi;
        var canvas = new CanvasConfig
        {
            PresetId = presetId,
            WidthMm = widthMm,
            HeightMm = heightMm,
            Orientation = c.Orientation,
            Dpi = dpi,
            DisplayUnit = c.DisplayUnit,
            BackgroundColor = HexColor.Normalize(c.BackgroundColor, baseState.Canvas.BackgroundColor),
            BleedMm = Math.Clamp(double.IsFinite(c.BleedMm) ? c.BleedMm : 0.0, 0.0, 10.0)
        };

        var l = data.Label;
        var customWeekdays = l.CustomWeekdays is { Length: 7 }
            ? l.CustomWeekdays.Select(static v => Truncate(v, AppConstants.MaxCustomWeekdayLength)).ToArray()
            : [.. baseState.Label.CustomWeekdays];
        var customMonths = l.CustomMonths is { Length: 12 }
            ? l.CustomMonths.Select(static v => Truncate(v, AppConstants.MaxCustomMonthLength)).ToArray()
            : [.. baseState.Label.CustomMonths];

        var label = new LabelConfig
        {
            WeekStart = l.WeekStart,
            WeekdayFormat = l.WeekdayFormat,
            CustomWeekdays = customWeekdays,
            MonthFormat = l.MonthFormat,
            CustomMonths = customMonths,
            ShowYearInHeader = l.ShowYearInHeader,
            ShowHolidays = l.ShowHolidays,
            ShowHolidayNames = l.ShowHolidayNames,
            FontStyle = l.FontStyle,
            HeaderFontScale = Math.Clamp(double.IsFinite(l.HeaderFontScale) && l.HeaderFontScale > 0 ? l.HeaderFontScale : 1.0, AppConstants.FontScaleMin, AppConstants.FontScaleMax),
            WeekdayFontScale = Math.Clamp(double.IsFinite(l.WeekdayFontScale) && l.WeekdayFontScale > 0 ? l.WeekdayFontScale : 1.0, AppConstants.FontScaleMin, AppConstants.FontScaleMax),
            DayFontScale = Math.Clamp(double.IsFinite(l.DayFontScale) && l.DayFontScale > 0 ? l.DayFontScale : 1.0, AppConstants.FontScaleMin, AppConstants.FontScaleMax),
            HeaderAlign = l.HeaderAlign,
            DayAlign = l.DayAlign,
            HolidayColor = HexColor.Normalize(l.HolidayColor, baseState.Label.HolidayColor),
            SundayColor = HexColor.Normalize(l.SundayColor, baseState.Label.SundayColor),
            SaturdayColor = HexColor.Normalize(l.SaturdayColor, baseState.Label.SaturdayColor),
            WeekdayColor = HexColor.Normalize(l.WeekdayColor, baseState.Label.WeekdayColor)
        };

        var y = data.Layout;
        var layout = new LayoutConfig
        {
            TemplateId = y.TemplateId,
            PhotoBorderless = y.PhotoBorderless,
            PhotoRatio = Math.Clamp(double.IsFinite(y.PhotoRatio) && y.PhotoRatio > 0 ? y.PhotoRatio : baseState.Layout.PhotoRatio, 0.35, 0.78),
            MarginMm = Math.Clamp(double.IsFinite(y.MarginMm) && y.MarginMm > 0 ? y.MarginMm : baseState.Layout.MarginMm, 4.0, 24.0),
            ShowSeparators = y.ShowSeparators,
            PhotoRadiusMm = Math.Clamp(double.IsFinite(y.PhotoRadiusMm) && y.PhotoRadiusMm > 0 ? y.PhotoRadiusMm : 0.0, 0.0, 12.0),
            PhotoBorderWidthMm = Math.Clamp(double.IsFinite(y.PhotoBorderWidthMm) && y.PhotoBorderWidthMm > 0 ? y.PhotoBorderWidthMm : 0.0, 0.0, 4.0),
            PhotoBorderColor = HexColor.Normalize(y.PhotoBorderColor, baseState.Layout.PhotoBorderColor),
            CollagePreset = y.CollagePreset,
            ShowPhotoCaption = y.ShowPhotoCaption,
            AutoCaptionFromExif = y.AutoCaptionFromExif,
            CaptionAlign = y.CaptionAlign
        };

        var v = data.Cover;
        var cover = new CoverConfig
        {
            Enabled = v.Enabled,
            ShowYear = v.ShowYear,
            YearText = Truncate(v.YearText, AppConstants.MaxCoverYearTextLength),
            Title = Truncate(v.Title, AppConstants.MaxCoverTitleLength),
            Subtitle = Truncate(v.Subtitle, AppConstants.MaxCoverSubtitleLength),
            LayoutStyle = v.LayoutStyle,
            TextColor = HexColor.Normalize(v.TextColor, baseState.Cover.TextColor),
            AccentColor = HexColor.Normalize(v.AccentColor, baseState.Cover.AccentColor),
            PhotoId = null,
            PhotoTransform = PhotoTransform.Default
        };

        return new NormalizedSettingsData(clampedYear, clampedStartMonth, data.Mode, canvas, label, layout, cover);
    }

    public static NormalizedSettingsData NormalizeSettingsData(JsonElement rawData)
    {
        var baseState = CalendarState.CreateInitial();
        if (rawData.ValueKind != JsonValueKind.Object)
        {
            return NormalizeSettingsData(ExtractTemplatePayload(baseState), baseState.Year, baseState.StartMonth);
        }

        var mode = EnumWireExtensions.ParseCalendarMode(GetStringOrNull(rawData, "mode"), baseState.Mode);
        var year = Math.Clamp(
            RoundToIntOrDefault(GetDoubleOrNull(rawData, "year"), baseState.Year),
            AppConstants.SerializerYearMin,
            AppConstants.SerializerYearMax);
        var startMonth = Math.Clamp(
            RoundToIntOrDefault(GetDoubleOrNull(rawData, "startMonth"), baseState.StartMonth),
            1,
            12);

        var sc = GetObjectOrDefault(rawData, "canvas");
        var presetRaw = GetStringOrNull(sc, "presetId");
        var presetId = presetRaw is not null && CanvasPresets.All.ContainsKey(presetRaw) ? presetRaw : "custom";
        var rawW = GetDoubleOrNull(sc, "widthMm");
        var rawH = GetDoubleOrNull(sc, "heightMm");
        var widthMm = Units.ClampMm(rawW.HasValue && rawW.Value != 0 ? rawW.Value : baseState.Canvas.WidthMm);
        var heightMm = Units.ClampMm(rawH.HasValue && rawH.Value != 0 ? rawH.Value : baseState.Canvas.HeightMm);
        var orientRaw = GetStringOrNull(sc, "orientation");
        var orientation = orientRaw is "landscape" or "portrait"
            ? EnumWireExtensions.ParsePaperOrientation(orientRaw)
            : (widthMm > heightMm ? PaperOrientation.Landscape : PaperOrientation.Portrait);
        var dpiCandidate = RoundToIntOrDefault(GetDoubleOrNull(sc, "dpi"), baseState.Canvas.Dpi);
        var dpi = AppConstants.DpiOptions.Contains(dpiCandidate) ? dpiCandidate : baseState.Canvas.Dpi;
        var canvas = new CanvasConfig
        {
            PresetId = presetId,
            WidthMm = widthMm,
            HeightMm = heightMm,
            Orientation = orientation,
            Dpi = dpi,
            DisplayUnit = GetStringOrNull(sc, "displayUnit") == "px" ? DisplayUnit.Px : DisplayUnit.Mm,
            BackgroundColor = HexColor.Normalize(GetStringOrNull(sc, "backgroundColor"), baseState.Canvas.BackgroundColor),
            BleedMm = Math.Clamp(GetDoubleOrNull(sc, "bleedMm") ?? 0.0, 0.0, 10.0)
        };

        var sl = GetObjectOrDefault(rawData, "label");
        var legacyScale = GetDoubleOrNull(sl, "fontScale") ?? 1.0;
        var headerScale = GetDoubleOrNull(sl, "headerFontScale") ?? legacyScale;
        var weekdayScale = GetDoubleOrNull(sl, "weekdayFontScale") ?? legacyScale;
        var dayScale = GetDoubleOrNull(sl, "dayFontScale") ?? legacyScale;

        var label = new LabelConfig
        {
            WeekStart = GetStringOrNull(sl, "weekStart") == "monday" ? WeekStart.Monday : WeekStart.Sunday,
            WeekdayFormat = EnumWireExtensions.ParseWeekdayFormat(GetStringOrNull(sl, "weekdayFormat"), baseState.Label.WeekdayFormat),
            CustomWeekdays = ReadFixedStringArray(sl, "customWeekdays", 7, AppConstants.MaxCustomWeekdayLength, baseState.Label.CustomWeekdays),
            MonthFormat = EnumWireExtensions.ParseMonthFormat(GetStringOrNull(sl, "monthFormat"), baseState.Label.MonthFormat),
            CustomMonths = ReadFixedStringArray(sl, "customMonths", 12, AppConstants.MaxCustomMonthLength, baseState.Label.CustomMonths),
            ShowYearInHeader = GetBoolOrDefault(sl, "showYearInHeader", true),
            ShowHolidays = GetBoolOrDefault(sl, "showHolidays", true),
            ShowHolidayNames = GetBoolOrDefault(sl, "showHolidayNames", true),
            FontStyle = EnumWireExtensions.ParseFontStyleId(GetStringOrNull(sl, "fontStyle"), baseState.Label.FontStyle),
            HeaderFontScale = Math.Clamp(headerScale != 0 ? headerScale : 1.0, AppConstants.FontScaleMin, AppConstants.FontScaleMax),
            WeekdayFontScale = Math.Clamp(weekdayScale != 0 ? weekdayScale : 1.0, AppConstants.FontScaleMin, AppConstants.FontScaleMax),
            DayFontScale = Math.Clamp(dayScale != 0 ? dayScale : 1.0, AppConstants.FontScaleMin, AppConstants.FontScaleMax),
            HeaderAlign = EnumWireExtensions.ParseHorizontalTextAlign(GetStringOrNull(sl, "headerAlign"), HorizontalTextAlign.Center),
            DayAlign = EnumWireExtensions.ParseHorizontalTextAlign(GetStringOrNull(sl, "dayAlign"), HorizontalTextAlign.Center),
            HolidayColor = HexColor.Normalize(GetStringOrNull(sl, "holidayColor"), baseState.Label.HolidayColor),
            SundayColor = HexColor.Normalize(GetStringOrNull(sl, "sundayColor"), baseState.Label.SundayColor),
            SaturdayColor = HexColor.Normalize(GetStringOrNull(sl, "saturdayColor"), baseState.Label.SaturdayColor),
            WeekdayColor = HexColor.Normalize(GetStringOrNull(sl, "weekdayColor"), baseState.Label.WeekdayColor)
        };

        var sy = GetObjectOrDefault(rawData, "layout");
        var rawRatio = GetDoubleOrNull(sy, "photoRatio");
        var rawMargin = GetDoubleOrNull(sy, "marginMm");
        var layout = new LayoutConfig
        {
            TemplateId = EnumWireExtensions.ParseLayoutTemplateId(GetStringOrNull(sy, "templateId"), baseState.Layout.TemplateId),
            PhotoBorderless = GetBoolOrDefault(sy, "photoBorderless", false),
            PhotoRatio = Math.Clamp(rawRatio.HasValue && rawRatio.Value != 0 ? rawRatio.Value : baseState.Layout.PhotoRatio, 0.35, 0.78),
            MarginMm = Math.Clamp(rawMargin.HasValue && rawMargin.Value != 0 ? rawMargin.Value : baseState.Layout.MarginMm, 4.0, 24.0),
            ShowSeparators = GetBoolOrDefault(sy, "showSeparators", true),
            PhotoRadiusMm = Math.Clamp(GetDoubleOrNull(sy, "photoRadiusMm") ?? 0.0, 0.0, 12.0),
            PhotoBorderWidthMm = Math.Clamp(GetDoubleOrNull(sy, "photoBorderWidthMm") ?? 0.0, 0.0, 4.0),
            PhotoBorderColor = HexColor.Normalize(GetStringOrNull(sy, "photoBorderColor"), baseState.Layout.PhotoBorderColor),
            CollagePreset = EnumWireExtensions.ParseCollagePresetId(GetStringOrNull(sy, "collagePreset"), CollagePresetId.Single),
            ShowPhotoCaption = GetBoolOrDefault(sy, "showPhotoCaption", false),
            AutoCaptionFromExif = GetBoolOrDefault(sy, "autoCaptionFromExif", true),
            CaptionAlign = EnumWireExtensions.ParseHorizontalTextAlign(GetStringOrNull(sy, "captionAlign"), HorizontalTextAlign.Left)
        };

        var sv = GetObjectOrDefault(rawData, "cover");
        var rawTitle = GetRawStringPreservingEmpty(sv, "title", baseState.Cover.Title);
        var cover = new CoverConfig
        {
            Enabled = GetBoolOrDefault(sv, "enabled", false),
            ShowYear = GetBoolOrDefault(sv, "showYear", true),
            YearText = Truncate(GetStringOrNull(sv, "yearText"), AppConstants.MaxCoverYearTextLength),
            Title = Truncate(rawTitle, AppConstants.MaxCoverTitleLength),
            Subtitle = Truncate(GetStringOrNull(sv, "subtitle"), AppConstants.MaxCoverSubtitleLength),
            LayoutStyle = EnumWireExtensions.ParseCoverLayoutStyle(GetStringOrNull(sv, "layoutStyle"), CoverLayoutStyle.PhotoTop),
            TextColor = HexColor.Normalize(GetStringOrNull(sv, "textColor"), baseState.Cover.TextColor),
            AccentColor = HexColor.Normalize(GetStringOrNull(sv, "accentColor"), baseState.Cover.AccentColor),
            PhotoId = null,
            PhotoTransform = PhotoTransform.Default
        };

        return new NormalizedSettingsData(year, startMonth, mode, canvas, label, layout, cover);
    }

    public static SheetAssignment[]? MigrateSnapshotAssignmentsJson(
        string jsonArray,
        IReadOnlySet<string>? validIds = null)
    {
        try
        {
            using var doc = JsonDocument.Parse(jsonArray);
            return MigrateSnapshotAssignments(doc.RootElement, validIds);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// v1 (photoId + extraSlots[]) または v2 (slots[]) の割当配列を v2 均質 Slots[4] 形式へ無損失変換する。
    /// </summary>
    public static SheetAssignment[]? MigrateSnapshotAssignments(
        JsonElement rawAssignments,
        IReadOnlySet<string>? validIds = null)
    {
        if (rawAssignments.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var result = new List<SheetAssignment>(rawAssignments.GetArrayLength());
        foreach (var item in rawAssignments.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                result.Add(SheetAssignment.CreateEmpty());
                continue;
            }

            var caption = GetStringOrNull(item, "caption") ?? string.Empty;
            PhotoSlot[] slots;

            if (item.TryGetProperty("slots", out var slotsElem) && slotsElem.ValueKind == JsonValueKind.Array)
            {
                var parsedSlots = new List<PhotoSlot?>();
                foreach (var se in slotsElem.EnumerateArray())
                {
                    parsedSlots.Add(ParseSlotElement(se));
                }

                slots = SlotAccessor.NormalizeSlots(parsedSlots, AppConstants.MaxCollageSlots, validIds);
            }
            else
            {
                var v1Id = GetStringOrNull(item, "photoId");
                var v1Transform = item.TryGetProperty("photoTransform", out var tfElem)
                    ? ParsePhotoTransformElement(tfElem)
                    : PhotoTransform.Default;
                List<PhotoSlot?>? extraSlots = null;

                if (item.TryGetProperty("extraSlots", out var esElem) && esElem.ValueKind == JsonValueKind.Array)
                {
                    extraSlots = [];
                    foreach (var ee in esElem.EnumerateArray())
                    {
                        extraSlots.Add(ParseSlotElement(ee));
                    }
                }

                slots = SlotAccessor.MigrateV1ToSlots(v1Id, v1Transform, extraSlots, AppConstants.MaxCollageSlots, validIds);
            }

            result.Add(new SheetAssignment(slots, caption));
        }

        return result.ToArray();
    }

    private static PhotoSlot? ParseSlotElement(JsonElement elem)
    {
        if (elem.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var photoId = GetStringOrNull(elem, "photoId");
        var transform = elem.TryGetProperty("photoTransform", out var tfElem)
            ? ParsePhotoTransformElement(tfElem)
            : PhotoTransform.Default;
        return new PhotoSlot(photoId, transform);
    }

    private static PhotoTransform ParsePhotoTransformElement(JsonElement elem)
    {
        if (elem.ValueKind != JsonValueKind.Object)
        {
            return PhotoTransform.Default;
        }

        return new PhotoTransform
        {
            FitMode = EnumWireExtensions.ParsePhotoFitMode(GetStringOrNull(elem, "fitMode"), PhotoFitMode.Cover),
            Zoom = GetDoubleOrNull(elem, "zoom") ?? 1.0,
            OffsetX = GetDoubleOrNull(elem, "offsetX") ?? 0.0,
            OffsetY = GetDoubleOrNull(elem, "offsetY") ?? 0.0,
            Brightness = GetDoubleOrNull(elem, "brightness") ?? 1.0,
            Contrast = GetDoubleOrNull(elem, "contrast") ?? 1.0,
            Saturation = GetDoubleOrNull(elem, "saturation") ?? 1.0,
            RotationDeg = RoundToIntOrDefault(GetDoubleOrNull(elem, "rotationDeg"), 0)
        }.Normalize();
    }

    private static JsonElement GetObjectOrDefault(JsonElement parent, string propertyName)
    {
        if (parent.ValueKind == JsonValueKind.Object
            && parent.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind == JsonValueKind.Object)
        {
            return prop;
        }

        return default;
    }

    private static string? GetStringOrNull(JsonElement parent, string propertyName)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(propertyName, out var prop))
        {
            return null;
        }

        return prop.ValueKind switch
        {
            JsonValueKind.String => prop.GetString(),
            JsonValueKind.Number => prop.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null
        };
    }

    private static string GetRawStringPreservingEmpty(JsonElement parent, string propertyName, string fallback)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(propertyName, out var prop))
        {
            return fallback;
        }

        if (prop.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return fallback;
        }

        return prop.ValueKind == JsonValueKind.String ? (prop.GetString() ?? fallback) : prop.GetRawText();
    }

    private static double? GetDoubleOrNull(JsonElement parent, string propertyName)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(propertyName, out var prop))
        {
            return null;
        }

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDouble(out var number) && double.IsFinite(number))
        {
            return number;
        }

        if (prop.ValueKind == JsonValueKind.String
            && double.TryParse(prop.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
            && double.IsFinite(parsed))
        {
            return parsed;
        }

        return null;
    }

    private static bool GetBoolOrDefault(JsonElement parent, string propertyName, bool fallback)
    {
        if (parent.ValueKind != JsonValueKind.Object || !parent.TryGetProperty(propertyName, out var prop))
        {
            return fallback;
        }

        return prop.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => fallback
        };
    }

    private static string[] ReadFixedStringArray(
        JsonElement parent,
        string propertyName,
        int expectedLength,
        int maxItemLength,
        string[] fallback)
    {
        if (parent.ValueKind != JsonValueKind.Object
            || !parent.TryGetProperty(propertyName, out var prop)
            || prop.ValueKind != JsonValueKind.Array
            || prop.GetArrayLength() != expectedLength)
        {
            return [.. fallback];
        }

        var arr = new string[expectedLength];
        var idx = 0;
        foreach (var item in prop.EnumerateArray())
        {
            var raw = item.ValueKind switch
            {
                JsonValueKind.String => item.GetString(),
                JsonValueKind.Number => item.GetRawText(),
                _ => string.Empty
            };
            arr[idx++] = Truncate(raw, maxItemLength);
        }

        return arr;
    }

    private static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length > maxLength ? value[..maxLength] : value;
    }

    private static int RoundToIntOrDefault(double? value, int fallback)
    {
        if (!value.HasValue || !double.IsFinite(value.Value) || value.Value == 0.0)
        {
            return fallback;
        }

        return (int)Math.Floor(value.Value + 0.5);
    }
}
