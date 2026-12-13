using System.Windows.Controls;

namespace DiskSteward.App.Features.Optimize;

public sealed partial class OptimizePage : Page
{
    public OptimizePage(OptimizeViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
    }
}
