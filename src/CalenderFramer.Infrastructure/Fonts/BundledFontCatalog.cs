using CalenderFramer.Core.Constants;

namespace CalenderFramer.Infrastructure.Fonts;

/// <summary>
/// 同梱静的 TrueType フォント (.ttf) およびライセンス文書のファイル一覧とパス解決を提供する。
/// </summary>
public static class BundledFontCatalog
{
    public const string FontsRelativeDir = "Assets/Fonts";
    public const string LicensesRelativeDir = "Assets/Licenses";
    public const string DistributedLicensesRelativeDir = "licenses";

    public static readonly IReadOnlyList<string> RequiredFontFileNames =
        FontStylePresets.Ordered
            .SelectMany(static p => new[]
            {
                p.RegularFileName,
                p.MediumFileName,
                p.BoldFileName,
                p.FallbackRegularFileName,
                p.FallbackMediumFileName,
                p.FallbackBoldFileName
            })
            .Where(static name => !string.IsNullOrEmpty(name))
            .Select(static name => name!)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    public static readonly IReadOnlyList<string> RequiredLicenseFileNames =
    [
        "OFL-NotoSansJP.txt",
        "OFL-NotoSerifJP.txt",
        "OFL-MPLUSRounded1c.txt",
        "OFL-Lora.txt",
        "OFL-BIZUDGothic.txt",
        "THIRD-PARTY-NOTICES.txt"
    ];

    public static string ResolveFontsDirectory(string? baseDirectory = null)
    {
        var root = baseDirectory ?? AppContext.BaseDirectory;
        return Path.Combine(root, "Assets", "Fonts");
    }

    public static string ResolveLicensesDirectory(string? baseDirectory = null)
    {
        var root = baseDirectory ?? AppContext.BaseDirectory;
        var distributed = Path.Combine(root, DistributedLicensesRelativeDir);
        if (Directory.Exists(distributed))
        {
            return distributed;
        }

        return Path.Combine(root, "Assets", "Licenses");
    }
}
