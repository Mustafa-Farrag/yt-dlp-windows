using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using YtDlpStudio.App.ViewModels;
using YtDlpStudio.Core.Models;

namespace YtDlpStudio.App.Views;

public sealed partial class QueuePage : Page
{
    public QueueViewModel ViewModel { get; }

    public QueuePage()
    {
        ViewModel = App.Current.Services.GetRequiredService<QueueViewModel>();
        InitializeComponent();
    }

    private void Pause_Click(object sender, RoutedEventArgs e) => ViewModel.PauseCommand.Execute((sender as FrameworkElement)?.Tag as DownloadItem);
    private void Resume_Click(object sender, RoutedEventArgs e) => ViewModel.ResumeCommand.Execute((sender as FrameworkElement)?.Tag as DownloadItem);
    private void Retry_Click(object sender, RoutedEventArgs e) => ViewModel.RetryCommand.Execute((sender as FrameworkElement)?.Tag as DownloadItem);
    private void Cancel_Click(object sender, RoutedEventArgs e) => ViewModel.CancelCommand.Execute((sender as FrameworkElement)?.Tag as DownloadItem);
    private void OpenFolder_Click(object sender, RoutedEventArgs e) => ViewModel.OpenFolderCommand.Execute((sender as FrameworkElement)?.Tag as DownloadItem);
    private void Remove_Click(object sender, RoutedEventArgs e) => ViewModel.RemoveCommand.Execute((sender as FrameworkElement)?.Tag as DownloadItem);
}
