namespace CalenderFramer.Application.Abstractions;

public sealed record ExportResult(
    string OutputFilePath,
    int PageOrFileCount,
    bool IsClamped,
    long FileSizeBytes,
    bool IsZipArchive);
