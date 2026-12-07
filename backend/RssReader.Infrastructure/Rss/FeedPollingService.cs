using Microsoft.Extensions.Logging;
using RssReader.Core.Abstractions;
using RssReader.Core.Models;

namespace RssReader.Infrastructure.Rss;

public sealed class FeedPollingService
{
    private readonly IUnitOfWork _uow;
    private readonly IRssFetcher _fetcher;
    private readonly ILogger<FeedPollingService> _log;

    public FeedPollingService(IUnitOfWork uow, IRssFetcher fetcher, ILogger<FeedPollingService> log)
    {
        _uow = uow;
        _fetcher = fetcher;
        _log = log;
    }

    public async Task<int> RefreshAllAsync(CancellationToken ct, bool force = false)
    {
        var feeds = _uow.Feeds.List().Where(f => f.Enabled).ToList();
        int added = 0;
        foreach (var f in feeds)
        {
            try
            {
                added += await RefreshOneAsync(f, ct, force);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Refresh failed for feed {Id} {Url}", f.Id, f.Url);
                _uow.Feeds.MarkError(f.Id, ex.Message);
            }
        }
        return added;
    }

    public async Task<int> RefreshOneAsync(long feedId, CancellationToken ct, bool force = false)
    {
        var feed = _uow.Feeds.Get(feedId);
        if (feed == null) return 0;
        return await RefreshOneAsync(feed, ct, force);
    }

    private async Task<int> RefreshOneAsync(Feed feed, CancellationToken ct, bool force)
    {
        // Conditional GET by default; user-triggered refresh passes force=true to
        // re-download the body even when etag / last-modified match upstream.
        var result = await _fetcher.FetchAsync(feed.Url, feed.ETag, feed.LastModified, ct, force);
        if (result == null)
        {
            if (force)
            {
                // force=true + null = network/parse failure. Do NOT mark-fetched
                // (we never got a 304 to confirm).
                _log.LogWarning("Force-refresh: no body for feed {Id} {Url}", feed.Id, feed.Url);
                _uow.Feeds.MarkError(feed.Id, "Refresh returned no content");
                return 0;
            }
            // null = either 304 Not Modified (nothing to do) or network/parse error
            var hasValidators = !string.IsNullOrEmpty(feed.ETag) || !string.IsNullOrEmpty(feed.LastModified);
            if (hasValidators)
            {
                // Got a 304 — validators still hold; clear any prior error.
                _uow.Feeds.MarkFetched(feed.Id, feed.ETag, feed.LastModified);
            }
            else
            {
                // First fetch or validators cleared — treat as error.
                _uow.Feeds.MarkError(feed.Id, "Feed returned no content on initial fetch");
            }
            return 0;
        }

        if (!string.IsNullOrEmpty(result.SiteUrl) && string.IsNullOrEmpty(feed.SiteUrl))
            feed.SiteUrl = result.SiteUrl;
        if (string.IsNullOrEmpty(feed.Title) || feed.Title == "Untitled")
            feed.Title = result.Title;
        if (!string.IsNullOrEmpty(result.Description) && string.IsNullOrEmpty(feed.Description))
            feed.Description = result.Description;
        _uow.Feeds.Update(feed);

        // Collect new articles, then batch-insert in a single transaction
        var newArticles = new List<Article>();
        foreach (var item in result.Articles.Take(50))
        {
            if (_uow.Articles.Exists(feed.Id, item.Guid, item.Link)) continue;
            newArticles.Add(new Article
            {
                FeedId = feed.Id,
                Guid = item.Guid,
                Link = item.Link,
                Title = item.Title,
                Author = item.Author,
                Summary = item.Summary,
                Content = item.Content,
                PublishedAt = item.PublishedAt
            });
        }
        int added = 0;
        if (newArticles.Count > 0)
        {
            added = _uow.Articles.InsertBatch(newArticles);
        }
        _uow.Feeds.MarkFetched(feed.Id, result.ETag, result.LastModified);
        return added;
    }
}