using Avalonia.Controls;
using Avalonia.Input;
using CalenderFramer.Desktop.Controls;
using CalenderFramer.Desktop.ViewModels.Inspector;

namespace CalenderFramer.Desktop.Views.Inspector;

public partial class InlineHexColorEditorView : UserControl
{
    public InlineHexColorEditorView()
    {
        InitializeComponent();

        HexInputBox.LostFocus += (_, _) => (DataContext as InlineHexColorEditorViewModel)?.ApplyHexInput();
        HexInputBox.KeyDown += OnHexKeyDown;

        Slider[] sliders = [SliderR, SliderG, SliderB];
        foreach (var slider in sliders)
        {
            SliderTransactionBinder.Bind(
                slider,
                () => (DataContext as InlineHexColorEditorViewModel)?.BeginLiveRgb(),
                () => (DataContext as InlineHexColorEditorViewModel)?.CommitLiveRgb());
        }
    }

    private void OnHexKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            (DataContext as InlineHexColorEditorViewModel)?.ApplyHexInput();
            e.Handled = true;
        }
    }
}
