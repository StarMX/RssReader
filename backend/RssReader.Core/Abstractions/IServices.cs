using RssReader.Core.Models;

namespace RssReader.Core.Abstractions;

public sealed record FetchedFeed(
    string Title,
    string? Description,
    string? SiteUrl,
    IReadOnlyList<FetchedArticle> Articles,
    string? ETag = null,
    string? LastModified = null);

public sealed record FetchedArticle(
    string? Guid,
    string? Link,
    string Title,
    string? Author,
    string? Summary,
    string? Content,
    DateTime? PublishedAt);

public interface IRssFetcher
{
    /// <summary>
    /// Fetch a feed. When <paramref name="force"/> is true, send no
    /// If-None-Match / If-Modified-Since validators even if <paramref name="etag"/>
    /// or <paramref name="lastModified"/> are non-empty (used for user-triggered
    /// "refresh now" actions where the body must be re-parsed).
    /// </summary>
    Task<FetchedFeed?> FetchAsync(string url, string? etag, string? lastModified, CancellationToken ct, bool force = false);
    Task<string?> DiscoverFeedUrlAsync(string pageUrl, CancellationToken ct);
}

public interface IPasswordHasher
{
    (string Hash, string Salt) Hash(string password);
    bool Verify(string password, string hash, string salt);
}

public interface IJwtTokenService
{
    string Issue(long userId, int passwordVersion, TimeSpan? lifetime = null);
    long? ValidateAndGetUserId(string token, out int passwordVersion);
}

public interface IOpmlService
{
    string Export(IEnumerable<Category> categories, IEnumerable<Feed> feeds);
    (IReadOnlyList<Category> Categories, IReadOnlyList<Feed> Feeds) Import(string xml);
}