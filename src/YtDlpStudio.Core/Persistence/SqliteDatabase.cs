using Microsoft.Data.Sqlite;

namespace YtDlpStudio.Core.Persistence;

public sealed class SqliteDatabase
{
    public string ConnectionString { get; }

    public SqliteDatabase(string? databasePath = null)
    {
        var path = databasePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YtDlpStudio",
            "ytdlpstudio.db");

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();
    }

    public SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection(ConnectionString);
        conn.Open();
        return conn;
    }

    public void Initialize()
    {
        using var conn = OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode = WAL;

            CREATE TABLE IF NOT EXISTS Downloads (
                Id TEXT PRIMARY KEY,
                Url TEXT NOT NULL,
                Title TEXT NOT NULL,
                Channel TEXT NULL,
                ThumbnailUrl TEXT NULL,
                Mode INTEGER NOT NULL,
                Preset INTEGER NOT NULL,
                Container INTEGER NOT NULL,
                CustomVideoFormatId TEXT NULL,
                CustomAudioFormatId TEXT NULL,
                SubtitlesJson TEXT NOT NULL,
                OutputDirectory TEXT NOT NULL,
                FilenameTemplate TEXT NOT NULL,
                Status INTEGER NOT NULL,
                ProgressPercent REAL NOT NULL,
                OutputFilePath TEXT NULL,
                ErrorMessage TEXT NULL,
                CreatedAt TEXT NOT NULL,
                CompletedAt TEXT NULL
            );

            CREATE TABLE IF NOT EXISTS Settings (
                Key TEXT PRIMARY KEY,
                Value TEXT NOT NULL
            );
            """;
        cmd.ExecuteNonQuery();
    }
}
