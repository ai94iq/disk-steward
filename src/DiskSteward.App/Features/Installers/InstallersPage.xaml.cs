using System.Windows.Controls;

namespace DiskSteward.App.Features.Installers;

public sealed partial class InstallersPage : Page
{
    public InstallersPage(InstallersViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
        Loaded += async (_, _) => await viewModel.EnsureLoadedAsync();
    }
}
