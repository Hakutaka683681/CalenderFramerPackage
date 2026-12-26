using Avalonia.Controls;
using Avalonia.Input;
using CalenderFramer.Desktop.Controls;
using CalenderFramer.Desktop.ViewModels.Inspector;

namespace CalenderFramer.Desktop.Views.Inspector;

public partial class LayoutTabView : UserControl
{
    public LayoutTabView()
    {
        InitializeComponent();

        Slider[] layoutSliders = [SliderPhotoRatio, SliderMarginMm, SliderPhotoRadius, SliderPhotoBorderWidth];
        foreach (var slider in layoutSliders)
        {
            SliderTransactionBinder.Bind(
                slider,
                () => (DataContext as LayoutTabViewModel)?.BeginLayoutSliderTransaction(),
                () => (DataContext as LayoutTabViewModel)?.CommitLayoutSliderTransaction());
        }

        SheetCaptionBox.GotFocus += (_, _) => (DataContext as LayoutTabViewModel)?.BeginCaptionEdit();
        SheetCaptionBox.LostFocus += (_, _) => (DataContext as LayoutTabViewModel)?.CommitCaptionEdit();
        SheetCaptionBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                (DataContext as LayoutTabViewModel)?.CommitCaptionEdit();
                e.Handled = true;
            }
        };

        TextBox[] coverBoxes = [CoverYearBox, CoverTitleBox, CoverSubtitleBox];
        foreach (var box in coverBoxes)
        {
            box.GotFocus += (_, _) => (DataContext as LayoutTabViewModel)?.BeginCoverTextEdit();
            box.LostFocus += (_, _) => (DataContext as LayoutTabViewModel)?.CommitCoverTextEdit();
            box.KeyDown += (_, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    (DataContext as LayoutTabViewModel)?.CommitCoverTextEdit();
                    e.Handled = true;
                }
            };
        }
    }
}
