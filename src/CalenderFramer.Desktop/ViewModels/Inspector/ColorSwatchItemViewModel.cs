using Avalonia.Media;
using CalenderFramer.Core.Layout;
using CommunityToolkit.Mvvm.Input;

namespace CalenderFramer.Desktop.ViewModels.Inspector;

public sealed class ColorSwatchItemViewModel
{
    public string Hex { get; }
    public IBrush FillBrush { get; }
    public bool IsActive { get; }
    public IRelayCommand SelectCommand { get; }

    public ColorSwatchItemViewModel(string hex, bool isActive, Action<string> onSelect)
    {
        Hex = HexColor.Normalize(hex);
        FillBrush = new SolidColorBrush(Color.Parse(Hex));
        IsActive = isActive;
        SelectCommand = new RelayCommand(() => onSelect(Hex));
    }
}
