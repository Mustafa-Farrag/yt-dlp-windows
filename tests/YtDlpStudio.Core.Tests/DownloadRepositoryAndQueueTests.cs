using Xunit;
using YtDlpStudio.Core.Models;
using YtDlpStudio.Core.Persistence;
using YtDlpStudio.Core.Services;

namespace YtDlpStudio.Core.Tests;

public class DownloadRepositoryAndQueueTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"YtDlpStudio_{Guid.NewGuid():N}.db");

    [Fact]
    public void Repository_RecoversInterruptedDownloadsAsPaused()
    {
        var db = new SqliteDatabase(_dbPath);
        db.Initialize();
        var repo = new DownloadRepository(db);

        var item = new DownloadItem
        {
            Url = "https://www.youtube.com/watch?v=123",
            Title = "Test Video",
            OutputDirectory = @"D:\Videos",
            Status = DownloadStatus.Downloading,
            ProgressPercent = 50
        };
        repo.Upsert(item);

        var loaded = repo.LoadAll();
        Assert.Single(loaded);
        Assert.Equal(DownloadStatus.Paused, loaded[0].Status);
        Assert.Equal(50, loaded[0].ProgressPercent);
    }

    [Fact]
    public async Task QueueManager_CompletesEnqueuedDownload()
    {
        var db = new SqliteDatabase(_dbPath);
        db.Initialize();
        var repo = new DownloadRepository(db);
        var fakeService = new FakeYtDlpService();
        var queue = new DownloadQueueManager(fakeService, repo, maxConcurrentDownloads: 2);

        var tcs = new TaskCompletionSource<DownloadItem>();
        queue.ItemCompleted += (_, completed) => tcs.TrySetResult(completed);

        var item = new DownloadItem
        {
            Url = "https://www.youtube.com/watch?v=123",
            Title = "Test",
            OutputDirectory = @"D:\Videos"
        };
        queue.Enqueue(item);

        var result = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(DownloadStatus.Completed, result.Status);
        Assert.Equal(100, result.ProgressPercent);
        Assert.Equal(@"D:\Videos\Test.mp4", result.OutputFilePath);
    }

    [Fact]
    public async Task QueueManager_RemoveDuringActiveDownload_DoesNotResurrectRow()
    {
        var db = new SqliteDatabase(_dbPath);
        db.Initialize();
        var repo = new DownloadRepository(db);
        var service = new ControllableYtDlpService();
        var queue = new DownloadQueueManager(service, repo, maxConcurrentDownloads: 2);

        var item = new DownloadItem { Url = "https://example.com/v", Title = "T", OutputDirectory = @"D:\Videos" };
        queue.Enqueue(item);

        // Wait for the download to actually start (service.DownloadAsync entered and is blocked).
        var gate = await service.WaitForCallAsync(item.Id, callIndex: 0, TimeSpan.FromSeconds(5));

        queue.Remove(item);

        // Let the canceled background task finish unwinding (its catch block, if unguarded, would
        // re-insert the row here).
        await WaitUntilAsync(() => gate.Task.IsCanceled, TimeSpan.FromSeconds(5));
        await Task.Delay(100); // let the task's finally/catch actually complete

        Assert.Empty(repo.LoadAll());
    }

    [Fact]
    public async Task QueueManager_PauseThenQuickResume_NewRunIsStillCancellable()
    {
        var db = new SqliteDatabase(_dbPath);
        db.Initialize();
        var repo = new DownloadRepository(db);
        var service = new ControllableYtDlpService();
        var queue = new DownloadQueueManager(service, repo, maxConcurrentDownloads: 2);

        var item = new DownloadItem { Url = "https://example.com/v", Title = "T", OutputDirectory = @"D:\Videos" };
        queue.Enqueue(item);
        var firstGate = await service.WaitForCallAsync(item.Id, callIndex: 0, TimeSpan.FromSeconds(5));

        queue.Pause(item);
        queue.Resume(item);
        var secondGate = await service.WaitForCallAsync(item.Id, callIndex: 1, TimeSpan.FromSeconds(5));

        // Give the first run's background task time to fully unwind (its finally used to remove
        // whatever CTS was registered under this item's id, including the second run's, if present).
        await WaitUntilAsync(() => firstGate.Task.IsCanceled, TimeSpan.FromSeconds(5));
        await Task.Delay(200);

        Assert.True(item.CanCancel);
        queue.Cancel(item);

        // If the bug were present, the second run's token would never be canceled and this would
        // time out instead of completing.
        await WaitUntilAsync(() => secondGate.Task.IsCanceled, TimeSpan.FromSeconds(5));
        Assert.Equal(DownloadStatus.Canceled, item.Status);
    }

    [Fact]
    public void QueueManager_ResumePending_RestartsItemsLeftQueued()
    {
        var db = new SqliteDatabase(_dbPath);
        db.Initialize();
        var repo = new DownloadRepository(db);

        // Simulate a previous run: a row that was never picked up before the app closed.
        repo.Upsert(new DownloadItem
        {
            Url = "https://example.com/v",
            Title = "Stuck",
            OutputDirectory = @"D:\Videos",
            Status = DownloadStatus.Queued
        });

        var service = new ControllableYtDlpService();
        var queue = new DownloadQueueManager(service, repo, maxConcurrentDownloads: 2);

        // Before the fix, nothing re-enqueues a Queued item on its own.
        queue.ResumePending();

        var started = SpinWait.SpinUntil(() => service.CallCount(queue.Items.Single().Id) > 0, TimeSpan.FromSeconds(5));
        Assert.True(started, "ResumePending() did not restart the item left Queued.");
    }

    [Fact]
    public async Task QueueManager_LoweringConcurrency_TakesEffectWithoutRestart()
    {
        var db = new SqliteDatabase(_dbPath);
        db.Initialize();
        var repo = new DownloadRepository(db);
        var service = new ControllableYtDlpService();
        var queue = new DownloadQueueManager(service, repo, maxConcurrentDownloads: 2);

        var a = new DownloadItem { Url = "https://example.com/a", Title = "A", OutputDirectory = @"D:\Videos" };
        var b = new DownloadItem { Url = "https://example.com/b", Title = "B", OutputDirectory = @"D:\Videos" };
        queue.Enqueue(a);
        queue.Enqueue(b);

        var gateA = await service.WaitForCallAsync(a.Id, callIndex: 0, TimeSpan.FromSeconds(5));
        var gateB = await service.WaitForCallAsync(b.Id, callIndex: 0, TimeSpan.FromSeconds(5));

        // Both running at concurrency 2. Lower it to 1, then let A finish: B is already running so
        // it keeps its slot, but a *third* item must now wait instead of starting immediately.
        queue.MaxConcurrentDownloads = 1;
        gateA.TrySetResult(true);
        await WaitUntilAsync(() => a.Status == DownloadStatus.Completed, TimeSpan.FromSeconds(5));

        var c = new DownloadItem { Url = "https://example.com/c", Title = "C", OutputDirectory = @"D:\Videos" };
        queue.Enqueue(c);

        var cStarted = await WaitUntilAsync(() => service.CallCount(c.Id) > 0, TimeSpan.FromMilliseconds(500));
        Assert.False(cStarted, "A third item started even though concurrency was lowered to 1 and B is still running.");

        gateB.TrySetResult(true);
        await WaitUntilAsync(() => service.CallCount(c.Id) > 0, TimeSpan.FromSeconds(5));
    }

    public void Dispose()
    {
        if (File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch { /* ignore */ }
        }
    }

    private static async Task<bool> WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (condition()) return true;
            await Task.Delay(20);
        }
        return condition();
    }

    private sealed class FakeYtDlpService : IYtDlpService
    {
        public Task<MediaMetadata> InspectUrlAsync(string url, bool flatPlaylist, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public Task<string?> DownloadAsync(DownloadItem item, IProgress<DownloadProgressUpdate> progress, CancellationToken ct = default)
        {
            progress.Report(new DownloadProgressUpdate(50, "5MiB/s", "00:05", 500, 1000, false, null));
            return Task.FromResult<string?>(@"D:\Videos\Test.mp4");
        }
    }

    /// <summary>
    /// A fake yt-dlp service whose DownloadAsync call blocks until the test explicitly completes
    /// (or the token is canceled), so tests can deterministically land in "mid-download" states.
    /// Each call gets its own gate, indexed per item so pause/resume races can be driven directly.
    /// </summary>
    private sealed class ControllableYtDlpService : IYtDlpService
    {
        private readonly object _lock = new();
        private readonly Dictionary<Guid, List<TaskCompletionSource<bool>>> _gatesByItem = new();

        public Task<MediaMetadata> InspectUrlAsync(string url, bool flatPlaylist, CancellationToken ct = default) =>
            throw new NotImplementedException();

        public async Task<string?> DownloadAsync(DownloadItem item, IProgress<DownloadProgressUpdate> progress, CancellationToken ct = default)
        {
            var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_lock)
            {
                if (!_gatesByItem.TryGetValue(item.Id, out var list))
                {
                    list = new List<TaskCompletionSource<bool>>();
                    _gatesByItem[item.Id] = list;
                }
                list.Add(gate);
            }

            using var reg = ct.Register(() => gate.TrySetCanceled(ct));
            await gate.Task;
            return $@"{item.OutputDirectory}\{item.Title}.mp4";
        }

        public int CallCount(Guid itemId)
        {
            lock (_lock) return _gatesByItem.TryGetValue(itemId, out var list) ? list.Count : 0;
        }

        /// <summary>Waits until the given call (0-based) for this item has started, and returns its gate.</summary>
        public async Task<TaskCompletionSource<bool>> WaitForCallAsync(Guid itemId, int callIndex, TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < deadline)
            {
                lock (_lock)
                {
                    if (_gatesByItem.TryGetValue(itemId, out var list) && list.Count > callIndex)
                        return list[callIndex];
                }
                await Task.Delay(20);
            }
            throw new TimeoutException($"Call #{callIndex} for item {itemId} never started.");
        }
    }
}
