using Avalonia.Controls;
using Avalonia.Input;
using CalenderFramer.Desktop.ViewModels.Modals;

namespace CalenderFramer.Desktop.Views.Modals;

public partial class ProjectModalView : UserControl
{
    public ProjectModalView()
    {
        InitializeComponent();

        TemplateNameBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && DataContext is ProjectModalViewModel vm)
            {
                if (vm.SaveMyTemplateCommand.CanExecute(null))
                {
                    vm.SaveMyTemplateCommand.Execute(null);
                }

                e.Handled = true;
            }
        };
    }
}
