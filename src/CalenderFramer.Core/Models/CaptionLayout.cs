namespace CalenderFramer.Core.Models;

public sealed record CaptionLayout(double X, double Y, double W, double H, double FontSizeMm)
{
    public RectMm ToRectMm() => new(X, Y, W, H);
}
