namespace RssReader.Core.Models;

public sealed class ArticleListItem
{
    public long Id { get; set; }
    public long FeedId { get; set; }
    public string FeedTitle { get; set; } = string.Empty;
    public string? FeedIconUrl { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Link { get; set; }
    public string? Author { get; set; }
    public string? Excerpt { get; set; }
    public DateTime? PublishedAt { get; set; }
    public bool IsRead { get; set; }
    public bool IsStarred { get; set; }
}

public sealed class ArticleDetail
{
    public long Id { get; set; }
    public long FeedId { get; set; }
    public string FeedTitle { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Link { get; set; }
    public string? Author { get; set; }
    public string? Summary { get; set; }
    public string? Content { get; set; }
    public DateTime? PublishedAt { get; set; }
    public DateTime FetchedAt { get; set; }
    public bool IsRead { get; set; }
    public bool IsStarred { get; set; }
}