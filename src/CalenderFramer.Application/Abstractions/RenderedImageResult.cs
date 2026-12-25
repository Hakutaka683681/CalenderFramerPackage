namespace CalenderFramer.Application.Abstractions;

public sealed record RenderedImageResult(
    byte[] Bytes,
    int WidthPx,
    int HeightPx,
    bool IsClamped);
