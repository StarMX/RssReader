using Microsoft.AspNetCore.Mvc;
using RssReader.Core.Abstractions;
using RssReader.Core.Models;
using RssReader.Infrastructure.Rss;

namespace RssReader.Api.Controllers;

[ApiController]
[Route("api/feeds")]
public sealed class FeedsController : ControllerBase
{
    private readonly IUnitOfWork _uow;
    private readonly IRssFetcher _fetcher;
    private readonly FeedPollingService _polling;
    private readonly ILogger<FeedsController> _log;

    private readonly IServiceScopeFactory _scopeFactory;
    
    public FeedsController(
        IUnitOfWork uow, IRssFetcher fetcher,
        FeedPollingService polling, ILogger<FeedsController> log,
        IServiceScopeFactory scopeFactory)
    {
        _uow = uow;
        _fetcher = fetcher;
        _polling = polling;
        _log = log;
        _scopeFactory = scopeFactory;
    }

    public sealed record FeedDto(
        long Id, long? CategoryId, string Url, string Title, string? Description,
        string? SiteUrl, string? IconUrl, int PollIntervalMinutes,
        DateTime? LastFetchedAt, string? LastError, bool Enabled, int UnreadCount);

    public sealed record CreateFeedRequest(string Url, long? CategoryId, int? PollIntervalMinutes);
    public sealed record UpdateFeedRequest(long? CategoryId, string? Title, int? PollIntervalMinutes, bool? Enabled);

    [HttpGet]
    public IActionResult List()
    {
        var feeds = _uow.Feeds.List().ToList();
        var feedIds = feeds.Select(f => f.Id).ToList();
        var unreadCounts = _uow.Articles.CountUnreadByFeedIds(feedIds);
        var list = feeds.Select(f => new FeedDto(
            f.Id, f.CategoryId, f.Url, f.Title, f.Description,
            f.SiteUrl, f.IconUrl, f.PollIntervalMinutes,
            f.LastFetchedAt, f.LastError, f.Enabled,
            unreadCounts.GetValueOrDefault(f.Id, 0))).ToList();
        return Ok(list);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateFeedRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req?.Url))
            return BadRequest(new { error = "url required" });
        if (!Uri.TryCreate(req.Url, UriKind.Absolute, out var uri))
            return BadRequest(new { error = "invalid url" });
        if (uri.Scheme != "http" && uri.Scheme != "https")
            return BadRequest(new { error = "only http/https supported" });

        if (_uow.Feeds.GetByUrl(req.Url) != null)
            return Conflict(new { error = "feed already exists" });

        // Optional: feed discovery if URL is not a direct feed
        string url = req.Url;
        FetchedFeed? result = null;
        try
        {
            result = await _fetcher.FetchAsync(url, null, null, ct);
        }
        catch
        {
            // try discovery
            try
            {
                var discovered = await _fetcher.DiscoverFeedUrlAsync(url, ct);
                if (discovered != null)
                {
                    url = discovered;
                    if (_uow.Feeds.GetByUrl(url) != null)
                        return Conflict(new { error = "feed already exists" });
                    result = await _fetcher.FetchAsync(url, null, null, ct);
                }
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Discovery failed for {Url}", req.Url);
            }
        }

        if (result == null)
            return BadRequest(new { error = "url is not a valid RSS/Atom feed" });

        var feed = new Feed
        {
            Url = url,
            Title = result.Title,
            Description = result.Description,
            SiteUrl = result.SiteUrl,
            CategoryId = req.CategoryId,
            PollIntervalMinutes = req.PollIntervalMinutes ?? 15,
            Enabled = true
        };
        var id = _uow.Feeds.Create(feed);
        feed.Id = id;

        // Insert first batch (up to 50 articles) in a single transaction
        var newArticles = new List<Article>();
        foreach (var item in result.Articles.Take(50))
        {
            if (_uow.Articles.Exists(id, item.Guid, item.Link)) continue;
            newArticles.Add(new Article
            {
                FeedId = id,
                Guid = item.Guid,
                Link = item.Link,
                Title = item.Title,
                Author = item.Author,
                Summary = item.Summary,
                Content = item.Content,
                PublishedAt = item.PublishedAt
            });
        }
        if (newArticles.Count > 0)
            _uow.Articles.InsertBatch(newArticles);
        _uow.Feeds.MarkFetched(id, etag: null, lastModified: null);

        return Created($"/api/feeds/{id}", new { id });
    }

    [HttpPut("{id:long}")]
    public IActionResult Update(long id, [FromBody] UpdateFeedRequest req)
    {
        var feed = _uow.Feeds.Get(id);
        if (feed == null) return NotFound();
        if (req.CategoryId.HasValue) feed.CategoryId = req.CategoryId;
        if (!string.IsNullOrEmpty(req.Title)) feed.Title = req.Title;
        if (req.PollIntervalMinutes.HasValue && req.PollIntervalMinutes.Value >= 1)
            feed.PollIntervalMinutes = req.PollIntervalMinutes.Value;
        if (req.Enabled.HasValue) feed.Enabled = req.Enabled.Value;
        _uow.Feeds.Update(feed);
        return NoContent();
    }

    [HttpDelete("{id:long}")]
    public IActionResult Delete(long id)
    {
        if (_uow.Feeds.Get(id) == null) return NotFound();
        // Offload cascade delete to background to avoid blocking on large feeds
        _ = Task.Run(() =>
        {
            try
            {
                using var scope = _scopeFactory.CreateAsyncScope();
                var scopeUow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var scopeLog = scope.ServiceProvider.GetRequiredService<ILogger<FeedsController>>();
                scopeUow.Feeds.Delete(id);
                scopeLog.LogInformation("Deleted feed {Id} (cascade delete done)", id);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Background feed delete failed for {Id}", id);
            }
        });
        return Accepted();
    }

    [HttpPost("refresh")]
    public IActionResult RefreshAll([FromQuery] bool force = false)
    {
        _ = Task.Run(async () =>
        {
            try { await _polling.RefreshAllAsync(CancellationToken.None, force); }
            catch (Exception ex) { _log.LogError(ex, "background refresh failed"); }
        });
        return Accepted(new { force });
    }

    [HttpPost("{id:long}/refresh")]
    public async Task<IActionResult> RefreshOne(long id, [FromQuery] bool force, CancellationToken ct)
    {
        var feed = _uow.Feeds.Get(id);
        if (feed == null) return NotFound();
        var added = await _polling.RefreshOneAsync(id, ct, force);
        return Ok(new { added });
    }

    [HttpPost("discover")]
    public async Task<IActionResult> Discover([FromBody] CreateFeedRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req?.Url) || !Uri.TryCreate(req.Url, UriKind.Absolute, out _))
            return BadRequest(new { error = "invalid url" });
        var url = await _fetcher.DiscoverFeedUrlAsync(req.Url, ct);
        return Ok(new { feedUrl = url });
    }
}