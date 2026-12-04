using System.Text.Json;
using Microsoft.Data.Sqlite;
using YtDlpStudio.Core.Models;

namespace YtDlpStudio.Core.Persistence;

public interface IDownloadRepository
{
    IReadOnlyList<DownloadItem> LoadAll();
    void Upsert(DownloadItem item);
    void Delete(Guid id);
    void ClearCompleted();
}

public sealed class DownloadRepository(SqliteDatabase db) : IDownloadRepository
{
    public IReadOnlyList<DownloadItem> LoadAll()
    {
        using var conn = db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM Downloads ORDER BY CreatedAt DESC;";

        var items = new List<DownloadItem>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var status = (DownloadStatus)reader.GetInt32(reader.GetOrdinal("Status"));
            // Recover interrupted active downloads as Paused so .part files can resume cleanly
            if (status is DownloadStatus.Downloading or DownloadStatus.FetchingMetadata or DownloadStatus.PostProcessing)
                status = DownloadStatus.Paused;

            var subsJson = reader.GetString(reader.GetOrdinal("SubtitlesJson"));
            var subs = JsonSerializer.Deserialize<SubtitleOptions>(subsJson) ?? new SubtitleOptions();

            items.Add(new DownloadItem
            {
                Id = Guid.Parse(reader.GetString(reader.GetOrdinal("Id"))),
                Url = reader.GetString(reader.GetOrdinal("Url")),
                Title = reader.GetString(reader.GetOrdinal("Title")),
                Channel = reader.IsDBNull(reader.GetOrdinal("Channel")) ? null : reader.GetString(reader.GetOrdinal("Channel")),
                ThumbnailUrl = reader.IsDBNull(reader.GetOrdinal("ThumbnailUrl")) ? null : reader.GetString(reader.GetOrdinal("ThumbnailUrl")),
                Mode = (DownloadMode)reader.GetInt32(reader.GetOrdinal("Mode")),
                Preset = (QualityPreset)reader.GetInt32(reader.GetOrdinal("Preset")),
                Container = (ContainerFormat)reader.GetInt32(reader.GetOrdinal("Container")),
                CustomVideoFormatId = reader.IsDBNull(reader.GetOrdinal("CustomVideoFormatId")) ? null : reader.GetString(reader.GetOrdinal("CustomVideoFormatId")),
                CustomAudioFormatId = reader.IsDBNull(reader.GetOrdinal("CustomAudioFormatId")) ? null : reader.GetString(reader.GetOrdinal("CustomAudioFormatId")),
                Subtitles = subs,
                OutputDirectory = reader.GetString(reader.GetOrdinal("OutputDirectory")),
                FilenameTemplate = reader.GetString(reader.GetOrdinal("FilenameTemplate")),
                Status = status,
                ProgressPercent = reader.GetDouble(reader.GetOrdinal("ProgressPercent")),
                OutputFilePath = reader.IsDBNull(reader.GetOrdinal("OutputFilePath")) ? null : reader.GetString(reader.GetOrdinal("OutputFilePath")),
                ErrorMessage = reader.IsDBNull(reader.GetOrdinal("ErrorMessage")) ? null : reader.GetString(reader.GetOrdinal("ErrorMessage")),
                CreatedAt = DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("CreatedAt"))),
                CompletedAt = reader.IsDBNull(reader.GetOrdinal("CompletedAt")) ? null : DateTimeOffset.Parse(reader.GetString(reader.GetOrdinal("CompletedAt")))
            });
        }
        return items;
    }

    public void Upsert(DownloadItem item)
    {
        using var conn = db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Downloads (
                Id, Url, Title, Channel, ThumbnailUrl, Mode, Preset, Container,
                CustomVideoFormatId, CustomAudioFormatId, SubtitlesJson,
                OutputDirectory, FilenameTemplate, Status, ProgressPercent,
                OutputFilePath, ErrorMessage, CreatedAt, CompletedAt
            ) VALUES (
                $Id, $Url, $Title, $Channel, $ThumbnailUrl, $Mode, $Preset, $Container,
                $CustomVideoFormatId, $CustomAudioFormatId, $SubtitlesJson,
                $OutputDirectory, $FilenameTemplate, $Status, $ProgressPercent,
                $OutputFilePath, $ErrorMessage, $CreatedAt, $CompletedAt
            )
            ON CONFLICT(Id) DO UPDATE SET
                Title = excluded.Title,
                Status = excluded.Status,
                ProgressPercent = excluded.ProgressPercent,
                OutputFilePath = excluded.OutputFilePath,
                ErrorMessage = excluded.ErrorMessage,
                CompletedAt = excluded.CompletedAt;
            """;

        cmd.Parameters.AddWithValue("$Id", item.Id.ToString());
        cmd.Parameters.AddWithValue("$Url", item.Url);
        cmd.Parameters.AddWithValue("$Title", item.Title);
        cmd.Parameters.AddWithValue("$Channel", (object?)item.Channel ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$ThumbnailUrl", (object?)item.ThumbnailUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$Mode", (int)item.Mode);
        cmd.Parameters.AddWithValue("$Preset", (int)item.Preset);
        cmd.Parameters.AddWithValue("$Container", (int)item.Container);
        cmd.Parameters.AddWithValue("$CustomVideoFormatId", (object?)item.CustomVideoFormatId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$CustomAudioFormatId", (object?)item.CustomAudioFormatId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$SubtitlesJson", JsonSerializer.Serialize(item.Subtitles));
        cmd.Parameters.AddWithValue("$OutputDirectory", item.OutputDirectory);
        cmd.Parameters.AddWithValue("$FilenameTemplate", item.FilenameTemplate);
        cmd.Parameters.AddWithValue("$Status", (int)item.Status);
        cmd.Parameters.AddWithValue("$ProgressPercent", item.ProgressPercent);
        cmd.Parameters.AddWithValue("$OutputFilePath", (object?)item.OutputFilePath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$ErrorMessage", (object?)item.ErrorMessage ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$CreatedAt", item.CreatedAt.ToString("O"));
        cmd.Parameters.AddWithValue("$CompletedAt", item.CompletedAt.HasValue ? item.CompletedAt.Value.ToString("O") : DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    public void Delete(Guid id)
    {
        using var conn = db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Downloads WHERE Id = $Id;";
        cmd.Parameters.AddWithValue("$Id", id.ToString());
        cmd.ExecuteNonQuery();
    }

    public void ClearCompleted()
    {
        using var conn = db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Downloads WHERE Status IN ($Completed, $Canceled, $Failed);";
        cmd.Parameters.AddWithValue("$Completed", (int)DownloadStatus.Completed);
        cmd.Parameters.AddWithValue("$Canceled", (int)DownloadStatus.Canceled);
        cmd.Parameters.AddWithValue("$Failed", (int)DownloadStatus.Failed);
        cmd.ExecuteNonQuery();
    }
}
