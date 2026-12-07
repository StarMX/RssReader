namespace RssReader.Core.Models;

public sealed class Feed
{
    public long Id { get; set; }
    public long? CategoryId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? SiteUrl { get; set; }
    public string? IconUrl { get; set; }
    public int PollIntervalMinutes { get; set; } = 15;
    public string? ETag { get; set; }
    public string? LastModified { get; set; }
    public DateTime? LastFetchedAt { get; set; }
    public string? LastError { get; set; }
    public bool Enabled { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}