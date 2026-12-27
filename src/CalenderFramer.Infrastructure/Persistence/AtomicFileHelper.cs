using System.Diagnostics;
using System.Text;

namespace CalenderFramer.Infrastructure.Persistence;

/// <summary>
/// 一時ファイル（.tmp）作成 → 原子的置換（File.Move overwrite）による安全なファイル I/O ヘルパー。
/// </summary>
internal static class AtomicFileHelper
{
    public static void WriteTextAtomically(string targetPath, string content)
    {
        var tmpPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(tmpPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tmpPath, targetPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tmpPath);
            throw;
        }
    }

    public static void WriteBytesAtomically(string targetPath, byte[] bytes)
    {
        var tmpPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(tmpPath, bytes);
            File.Move(tmpPath, targetPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tmpPath);
            throw;
        }
    }

    public static void CopyFileAtomically(string sourcePath, string targetPath)
    {
        var tmpPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.Copy(sourcePath, tmpPath, overwrite: true);
            File.Move(tmpPath, targetPath, overwrite: true);
        }
        catch
        {
            TryDeleteFile(tmpPath);
            throw;
        }
    }

    public static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex)
        {
            Trace.TraceWarning($"Failed to delete temporary/cache file '{path}': {ex.Message}");
        }
    }
}
