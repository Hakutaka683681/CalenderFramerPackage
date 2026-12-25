namespace CalenderFramer.Core.Models;

public readonly record struct RectMm(double X, double Y, double W, double H)
{
    public double Right => X + W;
    public double Bottom => Y + H;
}
