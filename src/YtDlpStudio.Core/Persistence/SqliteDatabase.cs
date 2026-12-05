using Microsoft.Data.Sqlite;

namespace YtDlpStudio.Core.Persistence;

public sealed class SqliteDatabase
{
    public string ConnectionString { get; }

    // Bump this and add a new `case N:` in ApplyMigration whenever the schema changes. Previously
    // there was no versioning at all, so any future schema change would have had no safe way to
    // migrate an existing user's ytdlpstudio.db.
    private const int CurrentSchemaVersion = 1;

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

        var storedVersion = GetUserVersion(conn);
        if (storedVersion > CurrentSchemaVersion)
        {
            // A newer build of the app (with a higher schema version than this one knows about)
            // already wrote this database. Don't guess at a downgrade path — leave it alone rather
            // than risk corrupting data this version doesn't understand.
            return;
        }

        // journal_mode can't be changed inside a transaction, so this runs before any migration's
        // transaction is opened below.
        using (var pragma = conn.CreateCommand())
        {
            pragma.CommandText = "PRAGMA journal_mode = WAL;";
            pragma.ExecuteNonQuery();
        }

        for (var version = storedVersion + 1; version <= CurrentSchemaVersion; version++)
        {
            using var transaction = conn.BeginTransaction();
            ApplyMigration(conn, transaction, version);
            SetUserVersion(conn, transaction, version);
            transaction.Commit();
        }
    }

    private static int GetUserVersion(SqliteConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA user_version;";
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static void SetUserVersion(SqliteConnection conn, SqliteTransaction transaction, int version)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = transaction;
        // PRAGMA doesn't support bound parameters; `version` is our own int constant, never user input.
        cmd.CommandText = $"PRAGMA user_version = {version};";
        cmd.ExecuteNonQuery();
    }

    private static void ApplyMigration(SqliteConnection conn, SqliteTransaction transaction, int targetVersion)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = transaction;

        switch (targetVersion)
        {
            case 1:
                // Baseline schema. CREATE TABLE IF NOT EXISTS keeps this safe to run even against a
                // database that already has these tables but had never recorded a user_version —
                // i.e. every ytdlpstudio.db written before this fix; it migrates those to version 1
                // in place without touching their existing data.
                cmd.CommandText = """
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
                break;

            // Add `case 2:`, `case 3:`, ... here for future schema changes (ALTER TABLE, new
            // tables, data backfills). Leave each prior case in place permanently, so a database
            // last opened at any older version can still be migrated forward step by step.
            default:
                throw new InvalidOperationException($"No migration defined for schema version {targetVersion}.");
        }
    }
}
