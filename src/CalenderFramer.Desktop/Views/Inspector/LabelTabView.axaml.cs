using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CalenderFramer.Desktop.Controls;
using CalenderFramer.Desktop.ViewModels.Inspector;

namespace CalenderFramer.Desktop.Views.Inspector;

public partial class LabelTabView : UserControl
{
    public LabelTabView()
    {
        InitializeComponent();

        Slider[] sliders = [SliderHeaderScale, SliderWeekdayScale, SliderDayScale];
        foreach (var slider in sliders)
        {
            SliderTransactionBinder.Bind(
                slider,
                () => (DataContext as LabelTabViewModel)?.BeginLiveScale(),
                () => (DataContext as LabelTabViewModel)?.CommitLiveScale());
        }
    }

    private void OnCustomCellGotFocus(object? sender, GotFocusEventArgs e)
    {
        if (sender is TextBox { DataContext: CustomTextCellViewModel cell })
        {
            cell.BeginEdit();
        }
    }

    private void OnCustomCellLostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is TextBox { DataContext: CustomTextCellViewModel cell })
        {
            cell.CommitEdit();
        }
    }

    private void OnCustomCellKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && sender is TextBox { DataContext: CustomTextCellViewModel cell })
        {
            cell.CommitEdit();
            e.Handled = true;
        }
    }
}
