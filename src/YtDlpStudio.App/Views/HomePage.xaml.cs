using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using WinRT.Interop;
using YtDlpStudio.App.ViewModels;
using YtDlpStudio.Core.Models;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.App.Views;

public sealed partial class HomePage : Page
{
    public HomeViewModel ViewModel { get; }

    public HomePage()
    {
        ViewModel = App.Current.Services.GetRequiredService<HomeViewModel>();
        InitializeComponent();

        ViewModel.VideoOrPlaylistPromptRequested += OnVideoOrPlaylistPromptRequested;
        ViewModel.PlaylistRequested += OnPlaylistRequested;
        ViewModel.OptionsRefreshed += OnOptionsRefreshed;
    }

    // The ComboBoxes are bound OneWay: the VM is the source of truth. A null SelectedItem is what
    // the control reports while its ItemsSource is being swapped, so it must never reach the VM.
    private void PresetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PresetCombo.SelectedItem is QualityPreset preset)
            ViewModel.SelectedPreset = preset;
    }

    private void ContainerCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ContainerCombo.SelectedItem is ContainerFormat container)
            ViewModel.SelectedContainer = container;
    }

    private void OnOptionsRefreshed(object? sender, EventArgs e)
    {
        // Defer until the ComboBoxes finished processing their new ItemsSource, and we are
        // no longer inside the Mode ComboBox's own SelectionChanged callback.
        DispatcherQueue.TryEnqueue(() =>
        {
            PresetCombo.SelectedItem = ViewModel.SelectedPreset;
            ContainerCombo.SelectedItem = ViewModel.SelectedContainer;
        });
    }

    public void SetUrlAndInspect(string url)
    {
        ViewModel.UrlInput = url;
        ViewModel.InspectCommand.Execute(null);
    }

    private async void Paste_Click(object sender, RoutedEventArgs e)
    {
        var content = Clipboard.GetContent();
        if (content.Contains(StandardDataFormats.Text))
        {
            ViewModel.UrlInput = (await content.GetTextAsync()).Trim();
        }
    }

    private async void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        var hwnd = WindowNative.GetWindowHandle(App.Current.Services.GetRequiredService<MainWindow>());
        InitializeWithWindow.Initialize(picker, hwnd);

        var folder = await picker.PickSingleFolderAsync();
        if (folder is not null)
        {
            ViewModel.OutputDirectory = folder.Path;
        }
    }

    private async void OnVideoOrPlaylistPromptRequested(object? sender, string url)
    {
        var dialog = new ContentDialog
        {
            Title = "Video in Playlist Detected",
            Content = "This URL points to a video inside a playlist. Would you like to inspect just this video or open the entire playlist checklist?",
            PrimaryButtonText = "Single Video",
            SecondaryButtonText = "Entire Playlist",
            CloseButtonText = "Cancel",
            XamlRoot = XamlRoot
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            await ViewModel.InspectSingleVideoAsync(YouTubeUrlClassifier.StripPlaylistFromVideoUrl(url));
        }
        else if (result == ContentDialogResult.Secondary)
        {
            await OpenPlaylistDialogAsync(url);
        }
    }

    private async void OnPlaylistRequested(object? sender, string url)
    {
        await OpenPlaylistDialogAsync(url);
    }

    private async Task OpenPlaylistDialogAsync(string url)
    {
        ViewModel.IsInspecting = true;
        try
        {
            var ytService = App.Current.Services.GetRequiredService<IYtDlpService>();
            var meta = await ytService.InspectUrlAsync(url, flatPlaylist: true);

            var dialog = new PlaylistPickerDialog(meta, ViewModel.SelectedMode, ViewModel.SelectedPreset, ViewModel.SelectedContainer, ViewModel.OutputDirectory, ViewModel.FilenameTemplate)
            {
                XamlRoot = XamlRoot
            };
            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            ViewModel.StatusError = ex.Message;
        }
        finally
        {
            ViewModel.IsInspecting = false;
        }
    }
}
