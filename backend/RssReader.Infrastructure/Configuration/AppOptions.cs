namespace RssReader.Infrastructure.Configuration;

public sealed class AppOptions
{
    public string DataDir { get; set; } = "./data";
    public int Port { get; set; } = 5080;
    public string JwtSecret { get; set; } = string.Empty;
    public int JwtLifetimeHours { get; set; } = 24;
    public int DefaultPollIntervalMinutes { get; set; } = 15;
    public string FrontendDist { get; set; } = "./frontend/dist";
    public int HttpRequestTimeoutSeconds { get; set; } = 30;
}