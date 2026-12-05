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

    // Ids removed via Remove(). A background download task that is still unwinding when the row
    // is deleted must not be allowed to Upsert the item back into the database afterwards.
    private readonly ConcurrentDictionary<Guid, byte> _removedIds = new();

    private readonly SemaphoreSlim _concurrencyGate;
    private int _maxConcurrent;

    // When MaxConcurrentDownloads is lowered, slots already in use must not be returned to the
    // semaphore on their next completion; this counts how many returns still need to be "eaten".
    private int _pendingSlotReduction;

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
            else if (diff < 0)
            {
                // Don't touch the semaphore now (an in-flight download may already hold a slot).
                // Instead, the next |diff| slot releases are absorbed instead of returned, so the
                // pool shrinks to the new limit as running downloads finish, without a restart.
                Interlocked.Add(ref _pendingSlotReduction, -diff);
            }
        }
    }

    /// <summary>
    /// Resumes items left in the <see cref="DownloadStatus.Queued"/> state by a previous run (e.g. the
    /// app was closed before they started). Call once after construction, after subscribing to
    /// <see cref="ItemCompleted"/>/<see cref="ItemFailed"/>, so no completions are missed.
    /// </summary>
    public void ResumePending()
    {
        foreach (var item in Items.Where(i => i.Status == DownloadStatus.Queued).ToList())
        {
            _ = ProcessItemAsync(item);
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

    /// <summary>
    /// Cancels every in-flight download's token without marking items Canceled, so on the next
    /// launch <see cref="IDownloadRepository.LoadAll"/> recovers them as Paused instead of losing
    /// them. Call this from app shutdown, before the process actually exits, as a graceful partner
    /// to the Job-Object kill-on-close backstop (which only catches a hard crash).
    /// </summary>
    public void CancelAllForShutdown()
    {
        foreach (var id in _activeCts.Keys.ToList())
        {
            if (_activeCts.TryRemove(id, out var cts))
            {
                cts.Cancel();
                cts.Dispose();
            }
        }
    }

    public void Remove(DownloadItem item)
    {
        // Must be set before Cancel()/the background task unwinds, so its OperationCanceledException
        // handler (which still has a reference to this item) knows not to Upsert it back in.
        _removedIds[item.Id] = 0;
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

    private void UpsertIfNotRemoved(DownloadItem item)
    {
        if (!_removedIds.ContainsKey(item.Id))
            _repository.Upsert(item);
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
            UpsertIfNotRemoved(item);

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
            UpsertIfNotRemoved(item);
            ItemCompleted?.Invoke(this, item);
        }
        catch (OperationCanceledException)
        {
            // Status already set to Paused/Canceled by the caller, or the item was Remove()d.
            UpsertIfNotRemoved(item);
        }
        catch (Exception ex)
        {
            item.Status = DownloadStatus.Failed;
            item.ErrorMessage = ex.Message;
            item.SpeedText = string.Empty;
            item.EtaText = string.Empty;
            UpsertIfNotRemoved(item);
            ItemFailed?.Invoke(this, item);
        }
        finally
        {
            // Only remove the CTS if it's still the one THIS run added. A Pause()+Resume() that
            // happened while this run was already unwinding will have put a new CTS under the same
            // key; removing unconditionally could rip out the new run's token, after which pausing
            // or canceling it would silently do nothing.
            ((ICollection<KeyValuePair<Guid, CancellationTokenSource>>)_activeCts)
                .Remove(new KeyValuePair<Guid, CancellationTokenSource>(item.Id, cts));
            cts.Dispose();

            _removedIds.TryRemove(item.Id, out _);

            if (gateAcquired)
            {
                // If concurrency was lowered while this slot was in use, absorb this release
                // instead of returning it, until the requested reduction has been paid off.
                bool absorbed = false;
                while (true)
                {
                    var pending = Volatile.Read(ref _pendingSlotReduction);
                    if (pending <= 0) break;
                    if (Interlocked.CompareExchange(ref _pendingSlotReduction, pending - 1, pending) == pending)
                    {
                        absorbed = true;
                        break;
                    }
                }

                if (!absorbed)
                    _concurrencyGate.Release();
            }
        }
    }
}
