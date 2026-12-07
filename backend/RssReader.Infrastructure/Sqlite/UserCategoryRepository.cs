using Microsoft.Data.Sqlite;
using RssReader.Core.Abstractions;
using RssReader.Core.Models;

namespace RssReader.Infrastructure.Sqlite;

public sealed class UserRepository : IUserRepository
{
    private readonly SqliteConnectionFactory _factory;
    public UserRepository(SqliteConnectionFactory factory) => _factory = factory;

    public User? GetSingleUser()
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, username, password_hash, password_salt, password_version, must_change_password, created_at, updated_at FROM users LIMIT 1";
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return null;
        return Map(reader);
    }

    public void UpdatePassword(User user)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE users SET password_hash=@h, password_salt=@s, password_version=password_version+1,
                             updated_at=@u, must_change_password=0 WHERE id=@id
            """;
        cmd.Parameters.AddWithValue("@h", user.PasswordHash);
        cmd.Parameters.AddWithValue("@s", user.PasswordSalt);
        cmd.Parameters.AddWithValue("@u", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("@id", user.Id);
        cmd.ExecuteNonQuery();
    }

    public void ClearMustChangePassword(long userId)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE users SET must_change_password=0, updated_at=@u WHERE id=@id";
        cmd.Parameters.AddWithValue("@u", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("@id", userId);
        cmd.ExecuteNonQuery();
    }

    public long Insert(User user)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO users (username, password_hash, password_salt, password_version, must_change_password, created_at, updated_at)
            VALUES (@u, @h, @s, 1, @mcp, @c, @c)
            """;
        cmd.Parameters.AddWithValue("@u", user.Username);
        cmd.Parameters.AddWithValue("@h", user.PasswordHash);
        cmd.Parameters.AddWithValue("@s", user.PasswordSalt);
        cmd.Parameters.AddWithValue("@mcp", user.MustChangePassword ? 1 : 0);
        var now = DateTime.UtcNow.ToString("O");
        cmd.Parameters.AddWithValue("@c", now);
        cmd.ExecuteNonQuery();
        using var idCmd = conn.CreateCommand();
        idCmd.CommandText = "SELECT last_insert_rowid()";
        return Convert.ToInt64(idCmd.ExecuteScalar());
    }

    private static User Map(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        Username = r.GetString(1),
        PasswordHash = r.GetString(2),
        PasswordSalt = r.GetString(3),
        PasswordVersion = r.GetInt32(4),
        MustChangePassword = r.GetInt32(5) == 1,
        CreatedAt = DateTime.Parse(r.GetString(6), null, System.Globalization.DateTimeStyles.RoundtripKind),
        UpdatedAt = DateTime.Parse(r.GetString(7), null, System.Globalization.DateTimeStyles.RoundtripKind)
    };
}

public sealed class CategoryRepository : ICategoryRepository
{
    private readonly SqliteConnectionFactory _factory;
    public CategoryRepository(SqliteConnectionFactory factory) => _factory = factory;

    public IEnumerable<Category> List()
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, parent_id, sort_order, created_at FROM categories ORDER BY sort_order, name";
        using var r = cmd.ExecuteReader();
        var list = new List<Category>();
        while (r.Read()) list.Add(Map(r));
        return list;
    }

    public Category? Get(long id)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT id, name, parent_id, sort_order, created_at FROM categories WHERE id=@id";
        cmd.Parameters.AddWithValue("@id", id);
        using var r = cmd.ExecuteReader();
        return r.Read() ? Map(r) : null;
    }

    public long Create(Category c)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "INSERT INTO categories (name, parent_id, sort_order, created_at) VALUES (@n, @p, @s, @c)";
        cmd.Parameters.AddWithValue("@n", c.Name);
        cmd.Parameters.AddWithValue("@p", (object?)c.ParentId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@s", c.SortOrder);
        cmd.Parameters.AddWithValue("@c", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
        using var idCmd = conn.CreateCommand();
        idCmd.CommandText = "SELECT last_insert_rowid()";
        return Convert.ToInt64(idCmd.ExecuteScalar());
    }

    public bool Update(Category c)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE categories SET name=@n, parent_id=@p, sort_order=@s WHERE id=@id";
        cmd.Parameters.AddWithValue("@n", c.Name);
        cmd.Parameters.AddWithValue("@p", (object?)c.ParentId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@s", c.SortOrder);
        cmd.Parameters.AddWithValue("@id", c.Id);
        return cmd.ExecuteNonQuery() > 0;
    }

    public bool Delete(long id)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM categories WHERE id=@id";
        cmd.Parameters.AddWithValue("@id", id);
        return cmd.ExecuteNonQuery() > 0;
    }

    public bool HasFeeds(long id)
    {
        using var conn = _factory.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM feeds WHERE category_id=@id LIMIT 1";
        cmd.Parameters.AddWithValue("@id", id);
        return cmd.ExecuteScalar() != null;
    }

    private static Category Map(SqliteDataReader r) => new()
    {
        Id = r.GetInt64(0),
        Name = r.GetString(1),
        ParentId = r.IsDBNull(2) ? null : r.GetInt64(2),
        SortOrder = r.GetInt32(3),
        CreatedAt = DateTime.Parse(r.GetString(4), null, System.Globalization.DateTimeStyles.RoundtripKind)
    };
}