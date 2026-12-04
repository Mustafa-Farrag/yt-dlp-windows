using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using YtDlpStudio.Core.Models;
using YtDlpStudio.Core.Persistence;

namespace YtDlpStudio.Core.Services;

public sealed class DownloadQueueManager
{
    private readonly IYtDlpService _ytDlpService;
    private readonly IDownloadRepository _repository;
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _activeCts = new();
    private readonly SemaphoreSlim _concurrencyGate;
    private int _maxConcurrent;

    public ObservableCollection<DownloadItem> Items { get; } = [];

    public event EventHandler<DownloadItem>? ItemCompleted;
    public event EventHandler<DownloadItem>? ItemFailed;

    public DownloadQueueManager(IYtDlpService ytDlpService, IDownloadRepository repository, int maxConcurrentDownloads = 2)
    {
        _ytDlpService = ytDlpService;
        _repository = repository;
        _maxConcurrent = Math.Clamp(maxConcurrentDownloads, 1, 5);
        _concurrencyGate = new SemaphoreSlim(_maxConcurrent, 5);

        foreach (var item in _repository.LoadAll())
        {
            Items.Add(item);
        }
    }

    public int MaxConcurrentDownloads
    {
        get => _maxConcurrent;
        set
        {
            var clamped = Math.Clamp(value, 1, 5);
            var diff = clamped - _maxConcurrent;
            _maxConcurrent = clamped;
            if (diff > 0)
            {
                _concurrencyGate.Release(diff);
            }
        }
    }

    public void Enqueue(DownloadItem item)
    {
        item.Status = DownloadStatus.Queued;
        item.ErrorMessage = null;
        Items.Insert(0, item);
        _repository.Upsert(item);
        _ = ProcessItemAsync(item);
    }

    public void EnqueueRange(IEnumerable<DownloadItem> items)
    {
        foreach (var item in items)
        {
            Enqueue(item);
        }
    }

    public void Pause(DownloadItem item)
    {
        if (!item.CanPause) return;
        item.Status = DownloadStatus.Paused;
        if (_activeCts.TryRemove(item.Id, out var cts))
        {
            cts.Cancel();
            cts.Dispose();
        }
        _repository.Upsert(item);
    }

    public void Resume(DownloadItem item)
    {
        if (!item.CanResume) return;
        item.Status = DownloadStatus.Queued;
        item.ErrorMessage = null;
        _repository.Upsert(item);
        _ = ProcessItemAsync(item);
    }

    public void Cancel(DownloadItem item)
    {
        if (!item.CanCancel) return;
        item.Status = DownloadStatus.Canceled;
        if (_activeCts.TryRemove(item.Id, out var cts))
        {
            cts.Cancel();
            cts.Dispose();
        }
        _repository.Upsert(item);
    }

    public void Retry(DownloadItem item)
    {
        if (!item.CanRetry) return;
        item.ProgressPercent = 0;
        item.ErrorMessage = null;
        item.Status = DownloadStatus.Queued;
        _repository.Upsert(item);
        _ = ProcessItemAsync(item);
    }

    public void PauseAll()
    {
        foreach (var item in Items.Where(i => i.CanPause).ToList())
        {
            Pause(item);
        }
    }

    public void Remove(DownloadItem item)
    {
        if (item.IsActive) Cancel(item);
        Items.Remove(item);
        _repository.Delete(item.Id);
    }

    public void ClearCompleted()
    {
        var toRemove = Items.Where(i => i.Status is DownloadStatus.Completed or DownloadStatus.Canceled or DownloadStatus.Failed).ToList();
        foreach (var item in toRemove)
        {
            Items.Remove(item);
        }
        _repository.ClearCompleted();
    }

    private async Task ProcessItemAsync(DownloadItem item)
    {
        var cts = new CancellationTokenSource();
        if (!_activeCts.TryAdd(item.Id, cts))
        {
            cts.Dispose();
            return;
        }

        bool gateAcquired = false;
        try
        {
            await _concurrencyGate.WaitAsync(cts.Token);
            gateAcquired = true;

            if (item.Status is DownloadStatus.Paused or DownloadStatus.Canceled)
                return;

            item.Status = DownloadStatus.Downloading;
            _repository.Upsert(item);

            var progress = new Progress<DownloadProgressUpdate>(update =>
            {
                if (item.Status is not (DownloadStatus.Downloading or DownloadStatus.PostProcessing))
                    return;

                if (update.Percent.HasValue)
                    item.ProgressPercent = update.Percent.Value;
                if (update.SpeedText is not null)
                    item.SpeedText = update.SpeedText;
                if (update.EtaText is not null)
                    item.EtaText = update.EtaText;
                if (update.DownloadedBytes.HasValue)
                    item.DownloadedBytes = update.DownloadedBytes.Value;
                if (update.TotalBytes.HasValue)
                    item.TotalBytes = update.TotalBytes.Value;
                if (update.IsPostProcessing && item.Status == DownloadStatus.Downloading)
                    item.Status = DownloadStatus.PostProcessing;
                if (update.FinalFilePath is not null)
                    item.OutputFilePath = update.FinalFilePath;
            });

            var outputPath = await _ytDlpService.DownloadAsync(item, progress, cts.Token);
            if (!string.IsNullOrEmpty(outputPath))
                item.OutputFilePath = outputPath;

            item.ProgressPercent = 100;
            item.SpeedText = string.Empty;
            item.EtaText = string.Empty;
            item.Status = DownloadStatus.Completed;
            item.CompletedAt = DateTimeOffset.UtcNow;
            _repository.Upsert(item);
            ItemCompleted?.Invoke(this, item);
        }
        catch (OperationCanceledException)
        {
            // Status already set to Paused or Canceled by caller
            _repository.Upsert(item);
        }
        catch (Exception ex)
        {
            item.Status = DownloadStatus.Failed;
            item.ErrorMessage = ex.Message;
            item.SpeedText = string.Empty;
            item.EtaText = string.Empty;
            _repository.Upsert(item);
            ItemFailed?.Invoke(this, item);
        }
        finally
        {
            _activeCts.TryRemove(item.Id, out _);
            cts.Dispose();
            if (gateAcquired)
                _concurrencyGate.Release();
        }
    }
}
