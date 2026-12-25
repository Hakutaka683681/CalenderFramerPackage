namespace CalenderFramer.Core.Models;

public readonly record struct PhotoPlacement(
    double Scale,
    double DrawnW,
    double DrawnH,
    double DrawX,
    double DrawY,
    double RawW,
    double RawH,
    int RotationDeg,
    double OverflowX,
    double OverflowY,
    int EffectiveDpi);
