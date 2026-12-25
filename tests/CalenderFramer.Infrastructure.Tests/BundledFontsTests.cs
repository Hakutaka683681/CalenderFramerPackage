using CalenderFramer.Infrastructure.Fonts;
using FluentAssertions;
using SkiaSharp;
using Xunit;

namespace CalenderFramer.Infrastructure.Tests;

public class BundledFontsTests
{
    [Fact]
    public void All14StaticTtfFontsAndLicenses_Exist()
    {
        var fontsDir = BundledFontCatalog.ResolveFontsDirectory();
        var licensesDir = BundledFontCatalog.ResolveLicensesDirectory();

        BundledFontCatalog.RequiredFontFileNames.Should().HaveCount(14);
        foreach (var file in BundledFontCatalog.RequiredFontFileNames)
        {
            var path = Path.Combine(fontsDir, file);
            File.Exists(path).Should().BeTrue($"font file should exist: {path}");
            new FileInfo(path).Length.Should().BeGreaterThan(100_000, $"font file should be valid size: {file}");
        }

        foreach (var license in BundledFontCatalog.RequiredLicenseFileNames)
        {
            var path = Path.Combine(licensesDir, license);
            File.Exists(path).Should().BeTrue($"license file should exist: {path}");
        }
    }

    [Fact]
    public void AllBundledFonts_LoadInSkiaSharpAndAreStaticFonts()
    {
        var fontsDir = BundledFontCatalog.ResolveFontsDirectory();
        const uint fvarTag = ((uint)'f' << 24) | ((uint)'v' << 16) | ((uint)'a' << 8) | 'r';

        foreach (var file in BundledFontCatalog.RequiredFontFileNames)
        {
            var path = Path.Combine(fontsDir, file);
            using var typeface = SKTypeface.FromFile(path);
            typeface.Should().NotBeNull($"SKTypeface.FromFile should load {file}");
            typeface.GetTableSize(fvarTag).Should().Be(0, $"{file} should be a static TTF without fvar table");
        }
    }

    [Fact]
    public void JapaneseBundledFonts_ContainAllRequiredCalendarGlyphs()
    {
        var fontsDir = BundledFontCatalog.ResolveFontsDirectory();
        const string requiredText =
            "0123456789日月火水木金土曜日睦月如月弥生卯月皐月水無月文月葉月長月神無月霜月師走元日成人の日建国記念の日天皇誕生日春分の日昭和の日憲法記念日みどりの日こどもの日海の日山の日敬老の日秋分の日スポーツの日文化の日勤労感謝の日振替休日国民の休日";

        var jpFontFiles = new[]
        {
            "NotoSansJP-Regular.ttf",
            "NotoSerifJP-Regular.ttf",
            "MPLUSRounded1c-Regular.ttf",
            "BIZUDGothic-Regular.ttf"
        };

        foreach (var file in jpFontFiles)
        {
            var path = Path.Combine(fontsDir, file);
            using var typeface = SKTypeface.FromFile(path);
            typeface.Should().NotBeNull();

            var glyphs = typeface.GetGlyphs(requiredText);
            for (var i = 0; i < requiredText.Length; i++)
            {
                glyphs[i].Should().NotBe(0, $"{file} is missing glyph for '{requiredText[i]}'");
            }
        }
    }
}
