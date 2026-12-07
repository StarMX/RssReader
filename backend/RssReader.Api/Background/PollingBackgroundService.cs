using RssReader.Core.Abstractions;
using RssReader.Infrastructure.Rss;

namespace RssReader.Api.Background;

public sealed class PollingBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PollingBackgroundService> _log;
    private readonly int _defaultInterval;

    public PollingBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<PollingBackgroundService> log,
        IConfiguration config)
    {
        _scopeFactory = scopeFactory;
        _log = log;
        _defaultInterval = config.GetValue<int>("App:DefaultPollIntervalMinutes", 15);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _log.LogInformation("Polling background service started; default interval {Min}m", _defaultInterval);

        // Initial delay to let the API start
        await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                var fetcher = scope.ServiceProvider.GetRequiredService<IRssFetcher>();
                var polling = scope.ServiceProvider.GetRequiredService<FeedPollingService>();

                var feeds = uow.Feeds.List().Where(f => f.Enabled).ToList();
                foreach (var f in feeds)
                {
                    if (stoppingToken.IsCancellationRequested) break;
                    var due = f.LastFetchedAt == null
                        || DateTime.UtcNow - f.LastFetchedAt.Value >= TimeSpan.FromMinutes(f.PollIntervalMinutes);
                    if (!due) continue;

                    try { await polling.RefreshOneAsync(f.Id, stoppingToken); }
                    catch (Exception ex)
                    {
                        _log.LogWarning(ex, "Periodic refresh failed for feed {Id}", f.Id);
                    }
                }
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Polling loop iteration failed");
            }

            try { await Task.Delay(TimeSpan.FromMinutes(_defaultInterval), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }

        _log.LogInformation("Polling background service stopped");
    }
}