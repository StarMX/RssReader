using Microsoft.Data.Sqlite;
using RssReader.Core.Abstractions;
using RssReader.Core.Models;

namespace RssReader.Infrastructure.Sqlite;

public sealed class ArticleRepository : IArticleRepository
{
    private const int MaxContentBytes = 64 * 1024;

    private readonly SqliteConnectionFactory _factory;
    public ArticleRepository(SqliteConnectionFactory factory) => _factory = factory;

    public (IReadOnlyList<ArticleListItem> Items, int Total) List(
        long? feedId, long? categoryId, bool unreadOnly, bool starredOnly,
        int page, int pageSize)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);
        var offset = (page - 1) * pageSize;

        var where = new List<string>();
        var parameters = new List<SqliteParameter>();

        if (feedId.HasValue)
        {
            where.Add("a.feed_id = @feedId");
            parameters.Add(new SqliteParameter("@feedId", feedId.Value));
        }
        if (categoryId.HasValue)
        {
            where.Add("f.category_id = @categoryId");
            parameters.Add(new SqliteParameter("@categoryId", categoryId.Value));
        }
        if (unreadOnly)
        {
            where.Add("a.is_read = 0");
        }
        if (starredOnly)
        {
            where.Add("a.is_starred = 1");
        }
        var whereClause = where.Count == 0 ? "" : "WHERE " + string.Join(" AND ", where);

        using var conn = _factory.Open();

        using (var countCmd = conn.CreateCommand())
        {
            countCmd.CommandText = $"""
                SELECT COUNT(*) FROM articles a JOIN feeds f ON f.id = a.feed_id {whereClause}
                """;
            countCmd.Parameters.AddRange(parameters.ToArray());
            var total = Convert.ToInt32(countCmd.ExecuteScalar());
            return (ListItems(conn, whereClause, parameters, offset, pageSize), total);
        }
    }

    private static List<ArticleListItem> ListItems(
        SqliteConnection conn, string whereClause, List<SqliteParameter> parameters,
        int offset, int pageSize)
    {
        var items = new List<ArticleListItem>();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            SELECT a.id, a.feed_id, f.title, f.icon_url, a.title, a.link, a.author, a.summary,
                   a.published_at, a.is_read, a.is_starred
            FROM articles a JOIN feeds f ON f.id = a.feed_id
            {whereClause}
            ORDER BY a.is_read ASC, COALESCE(a.published_at, a.fetched_at) DESC
            LIMIT @limit OFFSET @offset
            """;
        cmd.Parameters.AddRange(parameters.ToArray());
        cmd.Parameters.AddWithValue("@limit", pageSize);
        cmd.Parameters.AddWithValue("@offset", offset);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            items.Add(new ArticleListItem
            {
                Id = r.GetInt64(0),
                FeedId = r.GetInt64(1),
                FeedTitle = r.GetString(2),
                FeedIconUrl = r.IsDBNull(3) ? null : r.GetString(3),
                Title = r.GetString(4),
                Link = r.IsDBNull(5) ? null : r.GetString(5),
                Author = r.IsDBNull(6) ? null : r.GetString(6),
                Excerpt = r.IsDBNull(7) ? null : Truncate(r.GetString(7), 280),
                PublishedAt = r.IsDBNull(8) ? null : DateTimeCache.Parse(r.GetString(8)),
                IsRead = r.GetInt32(9) == 1,
                IsStarred = r.GetInt32(10) == 1
            });
        }
        return items;
    }

    public ArticleDetail? Get(long id)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT a.id, a.feed_id, f.title, a.title, a.link, a.author, a.summary, a.content,
                   a.published_at, a.fetched_at, a.is_read, a.is_starred
            FROM articles a JOIN feeds f ON f.id = a.feed_id
            WHERE a.id=@id
            """;
        cmd.Parameters.AddWithValue("@id", id);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new ArticleDetail
        {
            Id = r.GetInt64(0),
            FeedId = r.GetInt64(1),
            FeedTitle = r.GetString(2),
            Title = r.GetString(3),
            Link = r.IsDBNull(4) ? null : r.GetString(4),
            Author = r.IsDBNull(5) ? null : r.GetString(5),
            Summary = r.IsDBNull(6) ? null : r.GetString(6),
            Content = r.IsDBNull(7) ? null : r.GetString(7),
            PublishedAt = r.IsDBNull(8) ? null : DateTimeCache.Parse(r.GetString(8)),
            FetchedAt = DateTimeCache.Parse(r.GetString(9)),
            IsRead = r.GetInt32(10) == 1,
            IsStarred = r.GetInt32(11) == 1
        };
    }

    public bool Exists(long feedId, string? guid, string? link)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        if (!string.IsNullOrEmpty(guid))
        {
            cmd.CommandText = "SELECT 1 FROM articles WHERE feed_id=@f AND guid=@g LIMIT 1";
            cmd.Parameters.AddWithValue("@f", feedId);
            cmd.Parameters.AddWithValue("@g", guid);
        }
        else if (!string.IsNullOrEmpty(link))
        {
            cmd.CommandText = "SELECT 1 FROM articles WHERE feed_id=@f AND link=@l LIMIT 1";
            cmd.Parameters.AddWithValue("@f", feedId);
            cmd.Parameters.AddWithValue("@l", link);
        }
        else
        {
            return false;
        }
        return cmd.ExecuteScalar() != null;
    }

    public long Insert(Article a)
    {
        using var conn = _factory.Open();
        using var tx = conn.BeginTransaction();
        var content = Truncate(a.Content ?? string.Empty, MaxContentBytes);
        var summary = Truncate(a.Summary ?? string.Empty, 4096);
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO articles (feed_id, guid, link, title, author, summary, content,
                                  published_at, fetched_at, is_read, is_starred)
            VALUES (@feedId, @guid, @link, @title, @author, @summary, @content, @published, @fetched, 0, 0)
            """;
        cmd.Parameters.AddWithValue("@feedId", a.FeedId);
        cmd.Parameters.AddWithValue("@guid", (object?)a.Guid ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@link", (object?)a.Link ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@title", a.Title);
        cmd.Parameters.AddWithValue("@author", (object?)a.Author ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@summary", summary);
        cmd.Parameters.AddWithValue("@content", content);
        cmd.Parameters.AddWithValue("@published", a.PublishedAt.HasValue ? a.PublishedAt.Value.ToString("O") : (object)DBNull.Value);
        cmd.Parameters.AddWithValue("@fetched", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
        using var idCmd = conn.CreateCommand();
        idCmd.Transaction = tx;
        idCmd.CommandText = "SELECT last_insert_rowid()";
        var id = Convert.ToInt64(idCmd.ExecuteScalar());
        tx.Commit();
        return id;
    }

    public int InsertBatch(IReadOnlyList<Article> articles)
    {
        if (articles.Count == 0) return 0;
        using var conn = _factory.Open();
        using var tx = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO articles (feed_id, guid, link, title, author, summary, content,
                                  published_at, fetched_at, is_read, is_starred)
            VALUES (@feedId, @guid, @link, @title, @author, @summary, @content, @published, @fetched, 0, 0)
            """;
        int count = 0;
        var now = DateTime.UtcNow.ToString("O");
        foreach (var a in articles)
        {
            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("@feedId", a.FeedId);
            cmd.Parameters.AddWithValue("@guid", (object?)a.Guid ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@link", (object?)a.Link ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@title", a.Title);
            cmd.Parameters.AddWithValue("@author", (object?)a.Author ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@summary", Truncate(a.Summary ?? string.Empty, 4096));
            cmd.Parameters.AddWithValue("@content", Truncate(a.Content ?? string.Empty, MaxContentBytes));
            cmd.Parameters.AddWithValue("@published", a.PublishedAt.HasValue ? a.PublishedAt.Value.ToString("O") : (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@fetched", now);
            cmd.ExecuteNonQuery();
            count++;
        }
        tx.Commit();
        return count;
    }

    public void MarkRead(long id, bool isRead)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE articles SET is_read=@r WHERE id=@id";
        cmd.Parameters.AddWithValue("@r", isRead ? 1 : 0);
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    public int MarkAllRead(long? feedId, long? categoryId)
    {
        using var conn = _factory.Open();
        var where = new List<string> { "is_read = 0" };
        var parameters = new List<SqliteParameter>();
        if (feedId.HasValue)
        {
            where.Add("feed_id=@f");
            parameters.Add(new SqliteParameter("@f", feedId.Value));
        }
        if (categoryId.HasValue)
        {
            where.Add("feed_id IN (SELECT id FROM feeds WHERE category_id=@c)");
            parameters.Add(new SqliteParameter("@c", categoryId.Value));
        }
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE articles SET is_read=1 WHERE " + string.Join(" AND ", where);
        cmd.Parameters.AddRange(parameters.ToArray());
        return cmd.ExecuteNonQuery();
    }

    public void MarkStarred(long id, bool starred)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE articles SET is_starred=@s WHERE id=@id";
        cmd.Parameters.AddWithValue("@s", starred ? 1 : 0);
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
    }

    public (IReadOnlyList<ArticleListItem> Items, int Total) Search(string query, int page, int pageSize)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);
        var offset = (page - 1) * pageSize;
        using var conn = _factory.Open();

        var ftsQuery = BuildFtsQuery(query);

        using (var countCmd = conn.CreateCommand())
        {
            countCmd.CommandText = "SELECT COUNT(*) FROM articles_fts WHERE articles_fts MATCH @q";
            countCmd.Parameters.AddWithValue("@q", ftsQuery);
            var total = Convert.ToInt32(countCmd.ExecuteScalar());

            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT a.id, a.feed_id, f.title, f.icon_url, a.title, a.link, a.author, a.summary,
                       a.published_at, a.is_read, a.is_starred,
                       snippet(articles_fts, 1, '<mark>', '</mark>', '…', 16) AS title_snippet,
                       snippet(articles_fts, 2, '<mark>', '</mark>', '…', 24) AS summary_snippet
                FROM articles_fts
                JOIN articles a ON a.id = articles_fts.article_id
                JOIN feeds f ON f.id = a.feed_id
                WHERE articles_fts MATCH @q
                ORDER BY rank
                LIMIT @limit OFFSET @offset
                """;
            cmd.Parameters.AddWithValue("@q", ftsQuery);
            cmd.Parameters.AddWithValue("@limit", pageSize);
            cmd.Parameters.AddWithValue("@offset", offset);

            var items = new List<ArticleListItem>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                // Column layout:
                //  0:a.id 1:a.feed_id 2:f.title 3:f.icon_url 4:a.title 5:a.link
                //  6:a.author 7:a.summary 8:a.published_at 9:a.is_read 10:a.is_starred
                // 11:title_snippet 12:summary_snippet
                items.Add(new ArticleListItem
                {
                    Id = r.GetInt64(0),
                    FeedId = r.GetInt64(1),
                    FeedTitle = r.GetString(2),
                    FeedIconUrl = r.IsDBNull(3) ? null : r.GetString(3),
                    Title = r.IsDBNull(11) ? r.GetString(4) : r.GetString(11),
                    Link = r.IsDBNull(5) ? null : r.GetString(5),
                    Author = r.IsDBNull(6) ? null : r.GetString(6),
                    Excerpt = r.IsDBNull(12) ? (r.IsDBNull(7) ? null : Truncate(r.GetString(7), 280)) : r.GetString(12),
                    PublishedAt = r.IsDBNull(8) ? null : DateTimeCache.Parse(r.GetString(8)),
                    IsRead = r.GetInt32(9) == 1,
                    IsStarred = r.GetInt32(10) == 1
                });
            }
            return (items, total);
        }
    }

    public int CountUnread(long? feedId = null, long? categoryId = null)
    {
        using var conn = _factory.Open();
        var where = new List<string> { "is_read = 0" };
        var parameters = new List<SqliteParameter>();
        if (feedId.HasValue)
        {
            where.Add("feed_id=@f");
            parameters.Add(new SqliteParameter("@f", feedId.Value));
        }
        if (categoryId.HasValue)
        {
            where.Add("feed_id IN (SELECT id FROM feeds WHERE category_id=@c)");
            parameters.Add(new SqliteParameter("@c", categoryId.Value));
        }
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM articles WHERE " + string.Join(" AND ", where);
        cmd.Parameters.AddRange(parameters.ToArray());
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    public IReadOnlyDictionary<long, int> CountUnreadByFeedIds(IReadOnlyList<long> feedIds)
    {
        if (feedIds == null || feedIds.Count == 0)
            return new Dictionary<long, int>();

        using var conn = _factory.Open();
        var ids = feedIds.ToList();
        var parameters = new List<SqliteParameter>();
        var clauses = new List<string>();

        for (int i = 0; i < ids.Count; i++)
        {
            var paramName = $"@f{i}";
            clauses.Add($"feed_id = {paramName}");
            parameters.Add(new SqliteParameter(paramName, ids[i]));
        }

        var sql = $"""
            SELECT feed_id, COUNT(*)
            FROM articles
            WHERE is_read = 0 AND ({string.Join(" OR ", clauses)})
            GROUP BY feed_id
            """;

        var result = new Dictionary<long, int>();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = sql;
            cmd.Parameters.AddRange(parameters.ToArray());
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                result[r.GetInt64(0)] = r.GetInt32(1);
            }
        }

        // Ensure all feed IDs are present (even with 0 count)
        foreach (var fid in ids)
        {
            if (!result.ContainsKey(fid))
                result[fid] = 0;
        }

        return result;
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
    private static string BuildFtsQuery(string query)
    {
        // Sanitize: strip FTS5 operators, escape quotes, wrap each token with prefix match
        var tokens = query.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        var parts = new List<string>();
        foreach (var t in tokens)
        {
            var cleaned = t.Replace("\"", "").Replace("(", "").Replace(")", "").Replace(":", "").Trim();
            if (cleaned.Length == 0) continue;
            parts.Add($"\"{cleaned}\"*");
        }
        return string.Join(" AND ", parts);
    }
}