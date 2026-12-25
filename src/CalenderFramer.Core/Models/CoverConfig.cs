using CalenderFramer.Core.Layout;

namespace CalenderFramer.Core.Models;

public sealed class CoverConfig
{
    private string _textColor = "#1E293B";
    private string _accentColor = "#38BDF8";

    public bool Enabled { get; set; } = false;
    public bool ShowYear { get; set; } = true;
    public string YearText { get; set; } = string.Empty;
    public string Title { get; set; } = "MY PHOTO CALENDAR";
    public string Subtitle { get; set; } = string.Empty;
    public CoverLayoutStyle LayoutStyle { get; set; } = CoverLayoutStyle.PhotoTop;

    public string TextColor
    {
        get => _textColor;
        set => _textColor = HexColor.Normalize(value, "#1E293B");
    }

    public string AccentColor
    {
        get => _accentColor;
        set => _accentColor = HexColor.Normalize(value, "#38BDF8");
    }

    public string? PhotoId { get; set; }
    public PhotoTransform PhotoTransform { get; set; } = PhotoTransform.Default;

    public CoverConfig Clone() => new()
    {
        Enabled = Enabled,
        ShowYear = ShowYear,
        YearText = YearText,
        Title = Title,
        Subtitle = Subtitle,
        LayoutStyle = LayoutStyle,
        TextColor = TextColor,
        AccentColor = AccentColor,
        PhotoId = PhotoId,
        PhotoTransform = PhotoTransform.Normalize()
    };
}
