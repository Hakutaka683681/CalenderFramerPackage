using Avalonia.Controls;
using Avalonia.Input;
using CalenderFramer.Desktop.Controls;
using CalenderFramer.Desktop.ViewModels.Inspector;

namespace CalenderFramer.Desktop.Views.Inspector;

public partial class CanvasTabView : UserControl
{
    public CanvasTabView()
    {
        InitializeComponent();

        WidthInputBox.LostFocus += (_, _) => (DataContext as CanvasTabViewModel)?.ApplyCustomSizeInput();
        HeightInputBox.LostFocus += (_, _) => (DataContext as CanvasTabViewModel)?.ApplyCustomSizeInput();
        WidthInputBox.KeyDown += OnSizeKeyDown;
        HeightInputBox.KeyDown += OnSizeKeyDown;

        BgHexInputBox.LostFocus += (_, _) => (DataContext as CanvasTabViewModel)?.ApplyHexColorInput();
        BgHexInputBox.KeyDown += OnHexKeyDown;

        SliderTransactionBinder.Bind(
            SliderBgR,
            () => (DataContext as CanvasTabViewModel)?.BeginLiveColor(),
            () => (DataContext as CanvasTabViewModel)?.CommitLiveColor());
        SliderTransactionBinder.Bind(
            SliderBgG,
            () => (DataContext as CanvasTabViewModel)?.BeginLiveColor(),
            () => (DataContext as CanvasTabViewModel)?.CommitLiveColor());
        SliderTransactionBinder.Bind(
            SliderBgB,
            () => (DataContext as CanvasTabViewModel)?.BeginLiveColor(),
            () => (DataContext as CanvasTabViewModel)?.CommitLiveColor());
    }

    private void OnSizeKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            (DataContext as CanvasTabViewModel)?.ApplyCustomSizeInput();
            e.Handled = true;
        }
    }

    private void OnHexKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            (DataContext as CanvasTabViewModel)?.ApplyHexColorInput();
            e.Handled = true;
        }
    }
}
