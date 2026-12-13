using System.Windows.Controls;

namespace DiskSteward.App.Features.Purge;

public sealed partial class PurgePage : Page
{
    public PurgePage(PurgeViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
        Loaded += async (_, _) => await viewModel.EnsureLoadedAsync();
    }
}
