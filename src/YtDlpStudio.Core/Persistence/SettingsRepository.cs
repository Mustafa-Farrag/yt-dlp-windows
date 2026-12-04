using System.Text.Json;
using YtDlpStudio.Core.Models;

namespace YtDlpStudio.Core.Persistence;

public interface ISettingsRepository
{
    AppSettings Load();
    void Save(AppSettings settings);
}

public sealed class SettingsRepository(SqliteDatabase db) : ISettingsRepository
{
    private const string SettingsKey = "AppSettings";

    public AppSettings Load()
    {
        using var conn = db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Value FROM Settings WHERE Key = $Key;";
        cmd.Parameters.AddWithValue("$Key", SettingsKey);

        var raw = cmd.ExecuteScalar() as string;
        if (string.IsNullOrWhiteSpace(raw))
            return new AppSettings();

        return JsonSerializer.Deserialize<AppSettings>(raw) ?? new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        using var conn = db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO Settings (Key, Value) VALUES ($Key, $Value)
            ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value;
            """;
        cmd.Parameters.AddWithValue("$Key", SettingsKey);
        cmd.Parameters.AddWithValue("$Value", JsonSerializer.Serialize(settings));
        cmd.ExecuteNonQuery();
    }
}
