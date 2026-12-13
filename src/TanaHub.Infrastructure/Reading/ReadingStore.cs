using System.Text.Json;
using Microsoft.Data.Sqlite;
using TanaHub.Application.Services;
using TanaHub.Infrastructure.Settings;

namespace TanaHub.Infrastructure.Reading;

// Reader-only database. It cannot change LibraryEntries, exports, or sync state.
internal sealed class ReadingStore(string directory)
{
    private string KeyFile => Path.Combine(directory, "reader.key");

    private SqliteConnection Open()
    {
        Directory.CreateDirectory(directory);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(directory, "reader.db"),
            ForeignKeys = true,
            Pooling = false
        }.ToString());
        try
        {
            db.Open();
            using var setup = Command(db, """
                PRAGMA secure_delete = ON;
                CREATE TABLE IF NOT EXISTS Servers (
                    id TEXT PRIMARY KEY, kind TEXT NOT NULL, address TEXT NOT NULL,
                    config TEXT NOT NULL, secret TEXT NOT NULL, UNIQUE(kind, address)
                );
                CREATE TABLE IF NOT EXISTS Editions (
                    id TEXT PRIMARY KEY, media TEXT NOT NULL COLLATE NOCASE,
                    server TEXT NOT NULL REFERENCES Servers(id) ON DELETE CASCADE,
                    source TEXT NOT NULL, external TEXT NOT NULL, config TEXT NOT NULL,
                    bookmark TEXT, updated INTEGER NOT NULL,
                    UNIQUE(media, server, source, external)
                );
                CREATE TABLE IF NOT EXISTS LocalBookmarks (
                    fingerprint TEXT PRIMARY KEY, bookmark TEXT NOT NULL
                );
                """);
            setup.ExecuteNonQuery();
            return db;
        }
        catch
        {
            db.Dispose();
            throw;
        }
    }

    private static SqliteCommand Command(SqliteConnection db, string sql, params (string, object)[] parameters)
    {
        var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in parameters) cmd.Parameters.AddWithValue(name, value);
        return cmd;
    }

    private static T Read<T>(SqliteDataReader row, int field) =>
        JsonSerializer.Deserialize<T>(row.GetString(field)) ?? throw new ReadingException("The saved connection is unreadable.");

    private static ReadingEdition ReadEdition(SqliteDataReader row) => Read<ReadingEdition>(row, 0) with
    {
        Bookmark = row.IsDBNull(1) ? null : Read<ReadingBookmark>(row, 1)
    };

    internal ReadingState State(string? mediaId)
    {
        if (!File.Exists(Path.Combine(directory, "reader.db"))) return new([], []);
        var servers = new List<ReadingServer>();
        var editions = new List<ReadingEdition>();
        using var db = Open();
        using var cmd = Command(db, "SELECT config FROM Servers ORDER BY rowid");
        using (var rows = cmd.ExecuteReader())
            while (rows.Read()) servers.Add(Read<ReadingServer>(rows, 0));
        if (mediaId != null)
        {
            using var select = Command(db, "SELECT config, bookmark FROM Editions WHERE media=$media ORDER BY updated DESC, rowid DESC", ("$media", mediaId));
            using var rows = select.ExecuteReader();
            while (rows.Read()) editions.Add(ReadEdition(rows));
        }
        return new(servers, editions);
    }

    internal (ReadingServer Server, string Secret) Connection(string id)
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT config, secret FROM Servers WHERE id=$id", ("$id", id));
        using var row = cmd.ExecuteReader();
        if (!row.Read()) throw new ReadingException("This server has been disconnected. Choose another server.");
        return (Read<ReadingServer>(row, 0), LocalSecretProtector.Unprotect(row.GetString(1), KeyFile));
    }

    internal ReadingServer SaveServer(ReadingServer server, string secret)
    {
        using var db = Open();
        using var find = Command(db, "SELECT id FROM Servers WHERE kind=$kind AND address=$address",
            ("$kind", server.Kind), ("$address", server.Address));
        if (find.ExecuteScalar() is string previous) server = server with { Id = previous };
        var config = JsonSerializer.Serialize(server);
        // Settings must still be able to list and disconnect every server.
        // Reserve half the JSON frame for the selected title's editions.
        using var sizes = Command(db, "SELECT coalesce(sum(length(CAST(config AS BLOB))), 0) FROM Servers WHERE id<>$id",
            ("$id", server.Id));
        if ((long)sizes.ExecuteScalar()! + System.Text.Encoding.UTF8.GetByteCount(config) > 4 * 1024 * 1024)
            throw new ReadingException("Too many sources to list. Remove unused connections or reduce the source list on the server.");
        using var save = Command(db, """
            INSERT INTO Servers (id,kind,address,config,secret) VALUES ($id,$kind,$address,$config,$secret)
            ON CONFLICT(id) DO UPDATE SET config=excluded.config, secret=excluded.secret
            """, ("$id", server.Id), ("$kind", server.Kind), ("$address", server.Address),
            ("$config", config), ("$secret", LocalSecretProtector.Protect(secret, KeyFile)));
        save.ExecuteNonQuery();
        return server;
    }

    internal ReadingEdition SaveEdition(ReadingEdition edition)
    {
        using var db = Open();
        using var find = Command(db, """
            SELECT id FROM Editions WHERE media=$media AND server=$server AND source=$source AND external=$external
            """, ("$media", edition.MediaId), ("$server", edition.ServerId), ("$source", edition.Source.Id),
            ("$external", edition.ExternalId));
        if (find.ExecuteScalar() is string previous) edition = edition with { Id = previous };
        using var save = Command(db, """
            INSERT INTO Editions (id,media,server,source,external,config,updated)
            VALUES ($id,$media,$server,$source,$external,$config,$updated)
            ON CONFLICT(id) DO UPDATE SET config=excluded.config, updated=excluded.updated
            RETURNING config, bookmark
            """, ("$id", edition.Id), ("$media", edition.MediaId), ("$server", edition.ServerId),
            ("$source", edition.Source.Id), ("$external", edition.ExternalId),
            ("$config", JsonSerializer.Serialize(edition with { Bookmark = null })), ("$updated", DateTime.UtcNow.Ticks));
        using var row = save.ExecuteReader();
        row.Read();
        return ReadEdition(row);
    }

    internal ReadingEdition Edition(string id)
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT config, bookmark FROM Editions WHERE id=$id", ("$id", id));
        using var row = cmd.ExecuteReader();
        if (!row.Read()) throw new ReadingException("This edition is no longer linked. Choose an edition.");
        return ReadEdition(row);
    }

    internal void SaveBookmark(string id, ReadingBookmark mark)
    {
        using var db = Open();
        using var cmd = Command(db, "UPDATE Editions SET bookmark=$bookmark, updated=$updated WHERE id=$id",
            ("$id", id), ("$bookmark", JsonSerializer.Serialize(mark)), ("$updated", mark.SavedAt.UtcTicks));
        if (cmd.ExecuteNonQuery() != 1) throw new ReadingException("This edition is no longer linked.");
    }

    internal ReadingBookmark? LocalBookmark(string fingerprint)
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT bookmark FROM LocalBookmarks WHERE fingerprint=$id", ("$id", fingerprint));
        using var row = cmd.ExecuteReader();
        return row.Read() ? Read<ReadingBookmark>(row, 0) : null;
    }

    internal void SaveLocalBookmark(string fingerprint, ReadingBookmark mark)
    {
        // No file paths or book titles are kept. Reopening the same bytes,
        // including after a rename, restores one of the last 100 places.
        using var db = Open();
        using var cmd = Command(db, """
            INSERT OR REPLACE INTO LocalBookmarks (fingerprint, bookmark) VALUES ($id, $bookmark);
            DELETE FROM LocalBookmarks WHERE rowid IN
                (SELECT rowid FROM LocalBookmarks ORDER BY rowid DESC LIMIT -1 OFFSET 100);
            """, ("$id", fingerprint), ("$bookmark", JsonSerializer.Serialize(mark)));
        cmd.ExecuteNonQuery();
    }

    internal void Disconnect(string id)
    {
        using var db = Open();
        using var cmd = Command(db, "DELETE FROM Servers WHERE id=$id", ("$id", id));
        cmd.ExecuteNonQuery();
    }

    internal void Unlink(string id)
    {
        using var db = Open();
        using var cmd = Command(db, "DELETE FROM Editions WHERE id=$id", ("$id", id));
        cmd.ExecuteNonQuery();
    }
}
