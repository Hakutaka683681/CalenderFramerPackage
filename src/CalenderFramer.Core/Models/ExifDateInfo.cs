namespace CalenderFramer.Core.Models;

public sealed record ExifDateInfo(
    int Year,
    int Month,
    int Day,
    string DateStr,
    string Raw);
