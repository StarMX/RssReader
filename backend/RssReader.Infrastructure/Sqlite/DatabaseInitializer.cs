using Microsoft.Data.Sqlite;

namespace RssReader.Infrastructure.Sqlite;

public sealed class DatabaseInitializer
{
    private readonly SqliteConnectionFactory _factory;

    public DatabaseInitializer(SqliteConnectionFactory factory) => _factory = factory;

    public void Initialize()
    {
        using var conn = _factory.Open();
        using var tx = conn.BeginTransaction();

        Exec(conn, tx, """
            CREATE TABLE IF NOT EXISTS users (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                username TEXT NOT NULL UNIQUE,
                password_hash TEXT NOT NULL,
                password_salt TEXT NOT NULL,
                password_version INTEGER NOT NULL DEFAULT 1,
                must_change_password INTEGER NOT NULL DEFAULT 0,
                created_at TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            """);

        Exec(conn, tx, """
            CREATE TABLE IF NOT EXISTS categories (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT NOT NULL,
                parent_id INTEGER REFERENCES categories(id) ON DELETE SET NULL,
                sort_order INTEGER NOT NULL DEFAULT 0,
                created_at TEXT NOT NULL
            );
            """);
        Exec(conn, tx, "CREATE INDEX IF NOT EXISTS idx_categories_parent ON categories(parent_id);");

        Exec(conn, tx, """
            CREATE TABLE IF NOT EXISTS feeds (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                category_id INTEGER REFERENCES categories(id) ON DELETE SET NULL,
                url TEXT NOT NULL UNIQUE,
                title TEXT NOT NULL,
                description TEXT,
                site_url TEXT,
                icon_url TEXT,
                poll_interval_minutes INTEGER NOT NULL DEFAULT 15,
                etag TEXT,
                last_modified TEXT,
                last_fetched_at TEXT,
                last_error TEXT,
                enabled INTEGER NOT NULL DEFAULT 1,
                created_at TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            """);
        Exec(conn, tx, "CREATE INDEX IF NOT EXISTS idx_feeds_category ON feeds(category_id);");

        Exec(conn, tx, """
            CREATE TABLE IF NOT EXISTS articles (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                feed_id INTEGER NOT NULL REFERENCES feeds(id) ON DELETE CASCADE,
                guid TEXT,
                link TEXT,
                title TEXT NOT NULL,
                author TEXT,
                summary TEXT,
                content TEXT,
                published_at TEXT,
                fetched_at TEXT NOT NULL,
                is_read INTEGER NOT NULL DEFAULT 0,
                is_starred INTEGER NOT NULL DEFAULT 0
            );
            """);
        Exec(conn, tx, "CREATE INDEX IF NOT EXISTS idx_articles_feed ON articles(feed_id);");
        Exec(conn, tx, "CREATE INDEX IF NOT EXISTS idx_articles_unread ON articles(feed_id, is_read);");
        Exec(conn, tx, "CREATE INDEX IF NOT EXISTS idx_articles_starred ON articles(is_starred);");
        Exec(conn, tx, "CREATE INDEX IF NOT EXISTS idx_articles_published ON articles(published_at DESC);");
        // Composite indexes matching the dominant query patterns:
        //   (is_read, published_at)        – default sort when no feed filter
        //   (feed_id, is_read, published_at) – per-feed unread listing
        //   (feed_id, published_at)       – per-feed listing ignoring read state
        //   (is_starred, published_at)    – starred-only listing
        Exec(conn, tx, "CREATE INDEX IF NOT EXISTS idx_articles_read_published ON articles(is_read, published_at);");
        Exec(conn, tx, "CREATE INDEX IF NOT EXISTS idx_articles_feed_read_pub ON articles(feed_id, is_read, published_at);");
        Exec(conn, tx, "CREATE INDEX IF NOT EXISTS idx_articles_feed_published ON articles(feed_id, published_at);");
        Exec(conn, tx, "CREATE INDEX IF NOT EXISTS idx_articles_starred_published ON articles(is_starred, published_at);");
        // Partial index keeps the unread badge query fast as the table grows.
        Exec(conn, tx, "CREATE INDEX IF NOT EXISTS idx_articles_unread_partial ON articles(feed_id) WHERE is_read = 0;");
        Exec(conn, tx, "CREATE UNIQUE INDEX IF NOT EXISTS uq_articles_feed_guid ON articles(feed_id, guid) WHERE guid IS NOT NULL;");
        Exec(conn, tx, "CREATE UNIQUE INDEX IF NOT EXISTS uq_articles_feed_link ON articles(feed_id, link) WHERE link IS NOT NULL;");
        // ANALYZE keeps query planner statistics current for the new indexes.
        Exec(conn, tx, "ANALYZE;");

        // FTS5 virtual table for full-text search
        Exec(conn, tx, """
            CREATE VIRTUAL TABLE IF NOT EXISTS articles_fts USING fts5(
                article_id UNINDEXED,
                title,
                summary,
                content,
                tokenize = 'unicode61 remove_diacritics 2'
            );
            """);

        // Triggers to keep FTS in sync
        Exec(conn, tx, """
            CREATE TRIGGER IF NOT EXISTS articles_ai AFTER INSERT ON articles BEGIN
                INSERT INTO articles_fts(article_id, title, summary, content)
                VALUES (new.id, new.title, COALESCE(new.summary, ''), COALESCE(new.content, ''));
            END;
            """);
        Exec(conn, tx, """
            CREATE TRIGGER IF NOT EXISTS articles_ad AFTER DELETE ON articles BEGIN
                DELETE FROM articles_fts WHERE article_id = old.id;
            END;
            """);

        tx.Commit();
    }

    private static void Exec(SqliteConnection conn, SqliteTransaction tx, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}