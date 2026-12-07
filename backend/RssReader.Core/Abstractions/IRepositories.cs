using RssReader.Core.Models;

namespace RssReader.Core.Abstractions;

public interface IUserRepository
{
    User? GetSingleUser();
    void UpdatePassword(User user);
    void ClearMustChangePassword(long userId);
}

public interface ICategoryRepository
{
    IEnumerable<Category> List();
    Category? Get(long id);
    long Create(Category category);
    bool Update(Category category);
    bool Delete(long id);
    bool HasFeeds(long id);
}

public interface IFeedRepository
{
    IEnumerable<Feed> List();
    Feed? Get(long id);
    Feed? GetByUrl(string url);
    long Create(Feed feed);
    bool Update(Feed feed);
    bool Delete(long id);
    void MarkFetched(long id, string? etag, string? lastModified);
    void MarkError(long id, string error);
}

public interface IArticleRepository
{
    (IReadOnlyList<ArticleListItem> Items, int Total) List(
        long? feedId, long? categoryId, bool unreadOnly, bool starredOnly,
        int page, int pageSize);
    ArticleDetail? Get(long id);
    bool Exists(long feedId, string? guid, string? link);
    long Insert(Article article);
    int InsertBatch(IReadOnlyList<Article> articles);
    void MarkRead(long id, bool isRead);
    int MarkAllRead(long? feedId, long? categoryId);
    void MarkStarred(long id, bool starred);
    (IReadOnlyList<ArticleListItem> Items, int Total) Search(string query, int page, int pageSize);
    int CountUnread(long? feedId = null, long? categoryId = null);
    IReadOnlyDictionary<long, int> CountUnreadByFeedIds(IReadOnlyList<long> feedIds);
}

public interface IUnitOfWork
{
    IUserRepository Users { get; }
    ICategoryRepository Categories { get; }
    IFeedRepository Feeds { get; }
    IArticleRepository Articles { get; }
    void Initialize();
}