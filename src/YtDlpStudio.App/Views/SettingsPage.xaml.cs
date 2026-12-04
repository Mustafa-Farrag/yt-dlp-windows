using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using YtDlpStudio.App.ViewModels;

namespace YtDlpStudio.App.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel ViewModel { get; }

    public SettingsPage()
    {
        ViewModel = App.Current.Services.GetRequiredService<SettingsViewModel>();
        InitializeComponent();

        ViewModel.ThemeChanged += (_, mode) =>
        {
            App.Current.Services.GetRequiredService<MainWindow>().ApplyTheme(mode);
        };
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ViewModel.RefreshDiagnosticsAsync();
    }
}
