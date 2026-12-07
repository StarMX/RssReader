using Microsoft.AspNetCore.Mvc;
using RssReader.Core.Abstractions;

namespace RssReader.Api.Controllers;

[ApiController]
[Route("api/articles")]
public sealed class ArticlesController : ControllerBase
{
    private readonly IUnitOfWork _uow;
    public ArticlesController(IUnitOfWork uow) => _uow = uow;

    public sealed record ArticleDto(
        long Id, long FeedId, string FeedTitle, string? FeedIconUrl,
        string Title, string? Link, string? Author, string? Excerpt,
        DateTime? PublishedAt, bool IsRead, bool IsStarred);

    public sealed record ArticleDetailDto(
        long Id, long FeedId, string FeedTitle, string Title, string? Link,
        string? Author, string? Summary, string? Content,
        DateTime? PublishedAt, DateTime FetchedAt,
        bool IsRead, bool IsStarred);

    public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

    [HttpGet]
    public IActionResult List(
        [FromQuery] long? feedId,
        [FromQuery] long? categoryId,
        [FromQuery] bool unreadOnly = false,
        [FromQuery] bool starredOnly = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30)
    {
        var (items, total) = _uow.Articles.List(feedId, categoryId, unreadOnly, starredOnly, page, pageSize);
        return Ok(new PagedResult<ArticleDto>(
            items.Select(a => new ArticleDto(
                a.Id, a.FeedId, a.FeedTitle, a.FeedIconUrl,
                a.Title, a.Link, a.Author, a.Excerpt,
                a.PublishedAt, a.IsRead, a.IsStarred)).ToList(),
            total, page, pageSize));
    }

    [HttpGet("{id:long}")]
    public IActionResult Get(long id)
    {
        var a = _uow.Articles.Get(id);
        if (a == null) return NotFound();
        // Mark as read on view
        _uow.Articles.MarkRead(id, true);
        return Ok(new ArticleDetailDto(
            a.Id, a.FeedId, a.FeedTitle, a.Title, a.Link,
            a.Author, a.Summary, a.Content,
            a.PublishedAt, a.FetchedAt,
            true, a.IsStarred));
    }

    [HttpPost("{id:long}/read")]
    public IActionResult MarkRead(long id)
    {
        _uow.Articles.MarkRead(id, true);
        return Ok(new { isRead = true });
    }

    [HttpDelete("{id:long}/read")]
    public IActionResult MarkUnread(long id)
    {
        _uow.Articles.MarkRead(id, false);
        return Ok(new { isRead = false });
    }

    [HttpPost("read-all")]
    public IActionResult MarkAllRead([FromQuery] long? feedId, [FromQuery] long? categoryId)
    {
        var n = _uow.Articles.MarkAllRead(feedId, categoryId);
        return Ok(new { affected = n });
    }

    [HttpPost("{id:long}/star")]
    public IActionResult Star(long id)
    {
        _uow.Articles.MarkStarred(id, true);
        return Ok(new { isStarred = true });
    }

    [HttpDelete("{id:long}/star")]
    public IActionResult Unstar(long id)
    {
        _uow.Articles.MarkStarred(id, false);
        return Ok(new { isStarred = false });
    }

    [HttpGet("search")]
    public IActionResult Search([FromQuery] string q, [FromQuery] int page = 1, [FromQuery] int pageSize = 30)
    {
        if (string.IsNullOrWhiteSpace(q))
            return BadRequest(new { error = "q required" });
        var (items, total) = _uow.Articles.Search(q, page, pageSize);
        return Ok(new PagedResult<ArticleDto>(
            items.Select(a => new ArticleDto(
                a.Id, a.FeedId, a.FeedTitle, a.FeedIconUrl,
                a.Title, a.Link, a.Author, a.Excerpt,
                a.PublishedAt, a.IsRead, a.IsStarred)).ToList(),
            total, page, pageSize));
    }
}