using RssReader.Core.Abstractions;

namespace RssReader.Infrastructure.Sqlite;

public sealed class UnitOfWork : IUnitOfWork
{
    public IUserRepository Users { get; }
    public ICategoryRepository Categories { get; }
    public IFeedRepository Feeds { get; }
    public IArticleRepository Articles { get; }

    public UnitOfWork(SqliteConnectionFactory factory)
    {
        Users = new UserRepository(factory);
        Categories = new CategoryRepository(factory);
        Feeds = new FeedRepository(factory);
        Articles = new ArticleRepository(factory);
    }

    public void Initialize()
    {
        // Tables are created by DatabaseInitializer before this is invoked
    }
}