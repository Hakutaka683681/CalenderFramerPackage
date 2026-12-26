using Avalonia.Controls;
using CalenderFramer.Desktop.Controls;
using CalenderFramer.Desktop.ViewModels.Inspector;

namespace CalenderFramer.Desktop.Views.Inspector;

public partial class PhotoTabView : UserControl
{
    public PhotoTabView()
    {
        InitializeComponent();

        Slider[] sliders = [SliderBrightness, SliderContrast, SliderSaturation, SliderZoom, SliderOffsetX, SliderOffsetY];
        foreach (var slider in sliders)
        {
            SliderTransactionBinder.Bind(
                slider,
                () => (DataContext as PhotoTabViewModel)?.BeginLiveTransform(),
                () => (DataContext as PhotoTabViewModel)?.CommitLiveTransform());
        }
    }
}
