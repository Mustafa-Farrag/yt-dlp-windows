using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using YtDlpStudio.Core.Models;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.App.ViewModels;

public partial class QueueViewModel(DownloadQueueManager queueManager) : ObservableObject
{
    public ObservableCollection<DownloadItem> Items => queueManager.Items;

    [RelayCommand]
    private void Pause(DownloadItem? item)
    {
        if (item is not null) queueManager.Pause(item);
    }

    [RelayCommand]
    private void Resume(DownloadItem? item)
    {
        if (item is not null) queueManager.Resume(item);
    }

    [RelayCommand]
    private void Cancel(DownloadItem? item)
    {
        if (item is not null) queueManager.Cancel(item);
    }

    [RelayCommand]
    private void Retry(DownloadItem? item)
    {
        if (item is not null) queueManager.Retry(item);
    }

    [RelayCommand]
    private void Remove(DownloadItem? item)
    {
        if (item is not null) queueManager.Remove(item);
    }

    [RelayCommand]
    private void PauseAll() => queueManager.PauseAll();

    [RelayCommand]
    private void ClearCompleted() => queueManager.ClearCompleted();

    [RelayCommand]
    private void OpenFile(DownloadItem? item)
    {
        if (item?.OutputFilePath is not null && File.Exists(item.OutputFilePath))
        {
            Process.Start(new ProcessStartInfo(item.OutputFilePath) { UseShellExecute = true });
        }
    }

    [RelayCommand]
    private void OpenFolder(DownloadItem? item)
    {
        var dir = item?.OutputFilePath is not null && File.Exists(item.OutputFilePath)
            ? Path.GetDirectoryName(item.OutputFilePath)
            : item?.OutputDirectory;

        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
        }
    }
}
