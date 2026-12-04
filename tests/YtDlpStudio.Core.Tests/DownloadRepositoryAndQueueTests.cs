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

    public void Dispose()
    {
        if (File.Exists(_dbPath))
        {
            try { File.Delete(_dbPath); } catch { /* ignore */ }
        }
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
}
