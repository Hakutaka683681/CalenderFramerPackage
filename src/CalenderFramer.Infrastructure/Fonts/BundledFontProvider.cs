using System.Collections.Concurrent;
using System.Text;
using CalenderFramer.Core.Constants;
using CalenderFramer.Core.Models;
using SkiaSharp;

namespace CalenderFramer.Infrastructure.Fonts;

/// <summary>
/// 同梱静的 TrueType フォント (.ttf) を SkiaSharp でロード・キャッシュし、文字単位フォールバック解決を提供する。
/// </summary>
public sealed class BundledFontProvider : IDisposable
{
    private readonly string _fontsDirectory;
    private readonly ConcurrentDictionary<string, SKTypeface> _cache = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<int, SKTypeface?> _emojiFallbackCache = new();
    private bool _disposed;

    public BundledFontProvider(string? fontsDirectory = null)
    {
        _fontsDirectory = fontsDirectory ?? BundledFontCatalog.ResolveFontsDirectory();
    }

    public SKTypeface GetPrimaryTypeface(FontStyleId style, int weight = 400)
    {
        var preset = FontStylePresets.GetById(style);
        return GetByFileName(preset.GetFileNameForWeight(weight));
    }

    public SKTypeface? GetFallbackTypeface(FontStyleId style, int weight = 400)
    {
        var preset = FontStylePresets.GetById(style);
        var fallbackName = preset.GetFallbackFileNameForWeight(weight);
        return fallbackName is not null ? GetByFileName(fallbackName) : null;
    }

    public SKTypeface ResolveTypefaceForRune(Rune rune, FontStyleId style, int weight = 400)
    {
        var primary = GetPrimaryTypeface(style, weight);
        if (primary.ContainsGlyph(rune.Value))
        {
            return primary;
        }

        var fallback = GetFallbackTypeface(style, weight);
        if (fallback is not null && fallback.ContainsGlyph(rune.Value))
        {
            return fallback;
        }

        if (style != FontStyleId.Gothic)
        {
            var jpFallback = GetPrimaryTypeface(FontStyleId.Gothic, weight);
            if (jpFallback.ContainsGlyph(rune.Value))
            {
                return jpFallback;
            }
        }

        var matched = _emojiFallbackCache.GetOrAdd(
            rune.Value,
            static codePoint => SKFontManager.Default.MatchCharacter(codePoint));

        return matched ?? primary;
    }

    public SKTypeface GetByFileName(string fileName)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        return _cache.GetOrAdd(fileName, name =>
        {
            var fullPath = Path.Combine(_fontsDirectory, name);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException($"同梱フォントファイルが見つかりません: {fullPath}", fullPath);
            }

            return SKTypeface.FromFile(fullPath)
                ?? throw new InvalidOperationException($"同梱フォントの読み込みに失敗しました: {fullPath}");
        });
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var tf in _cache.Values)
        {
            tf.Dispose();
        }

        _cache.Clear();

        foreach (var tf in _emojiFallbackCache.Values)
        {
            tf?.Dispose();
        }

        _emojiFallbackCache.Clear();
    }
}
