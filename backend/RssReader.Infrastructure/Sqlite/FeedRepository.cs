using Microsoft.Data.Sqlite;
using RssReader.Core.Abstractions;
using RssReader.Core.Models;

namespace RssReader.Infrastructure.Sqlite;

public sealed class FeedRepository : IFeedRepository
{
    private readonly SqliteConnectionFactory _factory;
    public FeedRepository(SqliteConnectionFactory factory) => _factory = factory;

    public IEnumerable<Feed> List()
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, category_id, url, title, description, site_url, icon_url, poll_interval_minutes,
                   etag, last_modified, last_fetched_at, last_error, enabled, created_at, updated_at
            FROM feeds ORDER BY title
            """;
        using var r = cmd.ExecuteReader();
        var list = new List<Feed>();
        while (r.Read()) list.Add(Map(r));
        return list;
    }

    public Feed? Get(long id)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = SelectAll + " WHERE id=@id";
        cmd.Parameters.AddWithValue("@id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? Map(r) : null;
    }

    public Feed? GetByUrl(string url)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = SelectAll + " WHERE url=@url";
        cmd.Parameters.AddWithValue("@url", url);
        using var r = cmd.ExecuteReader();
        return r.Read() ? Map(r) : null;
    }

    public long Create(Feed f)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO feeds (category_id, url, title, description, site_url, icon_url,
                               poll_interval_minutes, etag, last_modified, last_fetched_at,
                               last_error, enabled, created_at, updated_at)
            VALUES (@categoryId, @url, @title, @desc, @site, @icon, @interval, NULL, NULL, NULL,
                    NULL, @enabled, @now, @now)
            """;
        BindCreateParams(cmd, f);
        cmd.ExecuteNonQuery();
        using var idCmd = conn.CreateCommand();
        idCmd.CommandText = "SELECT last_insert_rowid()";
        return Convert.ToInt64(idCmd.ExecuteScalar());
    }

    public bool Update(Feed f)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE feeds SET category_id=@categoryId, url=@url, title=@title, description=@desc,
                             site_url=@site, icon_url=@icon, poll_interval_minutes=@interval,
                             enabled=@enabled, updated_at=@now
            WHERE id=@id
            """;
        BindCreateParams(cmd, f);
        cmd.Parameters.AddWithValue("@id", f.Id);
        return cmd.ExecuteNonQuery() > 0;
    }

    public bool Delete(long id)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM feeds WHERE id=@id";
        cmd.Parameters.AddWithValue("@id", id);
        return cmd.ExecuteNonQuery() > 0;
    }

    public void MarkFetched(long id, string? etag, string? lastModified)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE feeds SET etag=@etag, last_modified=@lm, last_fetched_at=@now, last_error=NULL, updated_at=@now
            WHERE id=@id
            """;
        cmd.Parameters.AddWithValue("@etag", (object?)etag ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@lm", (object?)lastModified ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    public void MarkError(long id, string error)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE feeds SET last_error=@e, updated_at=@now WHERE id=@id";
        cmd.Parameters.AddWithValue("@e", error.Length > 1000 ? error[..1000] : error);
        cmd.Parameters.AddWithValue("@now", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    private const string SelectAll = """
        SELECT id, category_id, url, title, description, site_url, icon_url, poll_interval_minutes,
               etag, last_modified, last_fetched_at, last_error, enabled, created_at, updated_at
        FROM feeds
        """;

    private static void BindCreateParams(SqliteCommand cmd, Feed f)
    {
        var now = DateTime.UtcNow.ToString("O");
        cmd.Parameters.AddWithValue("@categoryId", (object?)f.CategoryId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@url", f.Url);
        cmd.Parameters.AddWithValue("@title", f.Title);
        cmd.Parameters.AddWithValue("@desc", (object?)f.Description ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@site", (object?)f.SiteUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@icon", (object?)f.IconUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@interval", f.PollIntervalMinutes);
        cmd.Parameters.AddWithValue("@enabled", f.Enabled ? 1 : 0);
        cmd.Parameters.AddWithValue("@now", now);
    }

    private static Feed Map(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        CategoryId = r.IsDBNull(1) ? null : r.GetInt64(1),
        Url = r.GetString(2),
        Title = r.GetString(3),
        Description = r.IsDBNull(4) ? null : r.GetString(4),
        SiteUrl = r.IsDBNull(5) ? null : r.GetString(5),
        IconUrl = r.IsDBNull(6) ? null : r.GetString(6),
        PollIntervalMinutes = r.GetInt32(7),
        ETag = r.IsDBNull(8) ? null : r.GetString(8),
        LastModified = r.IsDBNull(9) ? null : r.GetString(9),
        LastFetchedAt = r.IsDBNull(10) ? null : DateTimeCache.Parse(r.GetString(10)),
        LastError = r.IsDBNull(11) ? null : r.GetString(11),
        Enabled = r.GetInt32(12) == 1,
        CreatedAt = DateTimeCache.Parse(r.GetString(13)),
        UpdatedAt = DateTimeCache.Parse(r.GetString(14))
    };
}