using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Options;
using RssReader.Api.Auth;
using RssReader.Api.Background;
using RssReader.Api.Middleware;
using RssReader.Core.Abstractions;
using RssReader.Infrastructure.Auth;
using RssReader.Infrastructure.Configuration;
using RssReader.Infrastructure.Opml;
using RssReader.Infrastructure.Rss;
using RssReader.Infrastructure.Sqlite;

namespace RssReader.Api;

public partial class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Configuration.AddEnvironmentVariables(prefix: "RSS_");

        builder.Services.Configure<AppOptions>(builder.Configuration.GetSection("App"));
        var appOpts = builder.Configuration.GetSection("App").Get<AppOptions>() ?? new AppOptions();

        // Data directory + JWT secret defaults
        var dataDir = Environment.GetEnvironmentVariable("RSS_DATA_DIR") ?? appOpts.DataDir;
        if (!Path.IsPathRooted(dataDir)) dataDir = Path.Combine(Directory.GetCurrentDirectory(), dataDir);
        Directory.CreateDirectory(dataDir);

        var jwtSecret = Environment.GetEnvironmentVariable("RSS_JWT_SECRET")
                        ?? (!string.IsNullOrWhiteSpace(appOpts.JwtSecret) ? appOpts.JwtSecret : null)
                        ?? Environment.GetEnvironmentVariable("RSS_JWT_SECRET_KEY");

        if (string.IsNullOrWhiteSpace(jwtSecret))
        {
            // Persist a random secret so tokens survive restarts
            var secretFile = Path.Combine(dataDir, ".jwt-secret");
            if (System.IO.File.Exists(secretFile))
            {
                jwtSecret = System.IO.File.ReadAllText(secretFile).Trim();
            }
            else
            {
                var bytes = new byte[48];
                System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
                jwtSecret = Convert.ToBase64String(bytes);
                System.IO.File.WriteAllText(secretFile, jwtSecret);
                try { System.IO.File.SetUnixFileMode(secretFile,
                    UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { }
            }
        }

        var dbPath = Path.Combine(dataDir, "rssreader.db");
        var initialPwdFile = Path.Combine(dataDir, "INITIAL_PASSWORD.txt");

        // SQLite + repositories
        var factory = new SqliteConnectionFactory(dbPath);
        builder.Services.AddSingleton(factory);
        var initializer = new DatabaseInitializer(factory);
        initializer.Initialize();
        builder.Services.AddSingleton<IUnitOfWork>(_ => new UnitOfWork(factory));

        // Auth + JWT
        builder.Services.AddSingleton<IPasswordHasher, PasswordHasher>();
        builder.Services.AddSingleton<IJwtTokenService>(_ =>
            new JwtTokenService(jwtSecret, TimeSpan.FromHours(appOpts.JwtLifetimeHours)));

        // RSS
        builder.Services.AddHttpClient<IRssFetcher, RssFetcher>();

        // OPML
        builder.Services.AddSingleton<IOpmlService, OpmlService>();

        // Polling
        builder.Services.AddSingleton<Infrastructure.Rss.FeedPollingService>();
        builder.Services.AddHostedService<PollingBackgroundService>();

        // Controllers
        builder.Services.AddControllers()
            .AddJsonOptions(o =>
            {
                o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
            });

        // CORS for dev (Vite on 5173 -> 5080)
        builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
            p.AllowAnyHeader().AllowAnyMethod().AllowAnyOrigin()));

        // Brotli/Gzip response compression — major reduction in JSON payload size
        builder.Services.AddResponseCompression(opts =>
        {
            opts.EnableForHttps = true;
            opts.Providers.Add<BrotliCompressionProvider>();
            opts.Providers.Add<GzipCompressionProvider>();
            opts.MimeTypes = Microsoft.AspNetCore.ResponseCompression.ResponseCompressionDefaults.MimeTypes
                .Concat(new[] { "application/json", "application/xml", "text/html" });
        });
        builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = System.IO.Compression.CompressionLevel.Fastest);
        builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = System.IO.Compression.CompressionLevel.Fastest);

        var app = builder.Build();

        // Bootstrap: create default user if missing
        EnsureDefaultUser(app.Services, initialPwdFile);

        app.UseCors();
        app.UseResponseCompression();
        app.UseMiddleware<AuthMiddleware>();
        app.MapControllers();

        // Static files
        var frontendPath = Environment.GetEnvironmentVariable("RSS_FRONTEND_DIST")
                           ?? appOpts.FrontendDist;
        if (!Path.IsPathRooted(frontendPath))
        {
            // Resolve relative paths against the repo root, not the API project
            var repoRoot = ResolveRepoRoot();
            frontendPath = Path.GetFullPath(Path.Combine(repoRoot, frontendPath));
        }
        if (Directory.Exists(frontendPath))
        {
            app.Logger.LogInformation("Serving frontend from {Path}", frontendPath);
            app.UseDefaultFiles();
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(frontendPath),
                OnPrepareResponse = ctx =>
                {
                    // Hashed assets (vite output) get long-term caching; index.html stays short-lived
                    var path = ctx.File.PhysicalPath ?? "";
                    var name = Path.GetFileName(path);
                    var isHashedAsset = name.Contains('-') && (name.EndsWith(".js") || name.EndsWith(".css") || name.EndsWith(".woff2"));
                    if (isHashedAsset)
                    {
                        ctx.Context.Response.Headers["Cache-Control"] = "public, max-age=31536000, immutable";
                    }
                    else
                    {
                        ctx.Context.Response.Headers["Cache-Control"] = "no-cache, must-revalidate";
                    }
                }
            });
            app.MapFallback("{*path:nonfile}", async ctx =>
            {
                var indexPath = Path.Combine(frontendPath, "index.html");
                if (System.IO.File.Exists(indexPath))
                {
                    ctx.Response.ContentType = "text/html; charset=utf-8";
                    await ctx.Response.SendFileAsync(indexPath);
                }
                else
                {
                    ctx.Response.StatusCode = 404;
                }
            });
        }
        else
        {
            app.Logger.LogWarning("Frontend dist not found at {Path}", frontendPath);
        }

        // Initial password endpoint (public)
        app.MapGet("/api/initial-password", () =>
        {
            if (System.IO.File.Exists(initialPwdFile))
            {
                return Results.Ok(new { exists = true });
            }
            return Results.Ok(new { exists = false });
        }).WithMetadata(new RssReader.Api.Middleware.AllowAllowAnonymousAttribute());

        var port = int.TryParse(Environment.GetEnvironmentVariable("RSS_PORT"), out var p) ? p : appOpts.Port;
        app.Urls.Clear();
        app.Urls.Add($"http://0.0.0.0:{port}");

        app.Logger.LogInformation("RSS Reader starting on http://0.0.0.0:{Port}", port);
        app.Logger.LogInformation("Data dir: {Dir}, DB: {Db}", dataDir, dbPath);

        app.Run();
    }

    private static string ResolveRepoRoot()
    {
        var d = new DirectoryInfo(Directory.GetCurrentDirectory());
        // Walk up looking for the .slnx / .sln
        while (d != null)
        {
            if (d.EnumerateFiles("*.slnx").Any() || d.EnumerateFiles("*.sln").Any())
                return d.FullName;
            d = d.Parent;
        }
        // Fallback: walk up looking for a sibling "frontend" directory
        d = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (d?.Parent != null)
        {
            if (Directory.Exists(Path.Combine(d.Parent.FullName, "frontend")))
                return d.Parent.FullName;
            d = d.Parent;
        }
        return Directory.GetCurrentDirectory();
    }

    private static void EnsureDefaultUser(IServiceProvider sp, string initialPwdFile)
    {
        using var scope = sp.CreateScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        if (uow.Users.GetSingleUser() != null) return;

        // Generate random initial password
        var bytes = new byte[9];
        System.Security.Cryptography.RandomNumberGenerator.Fill(bytes);
        var pwd = Convert.ToBase64String(bytes).Replace("+", "-").Replace("/", "_").TrimEnd('=');
        var (hash, salt) = hasher.Hash(pwd);

        var user = new RssReader.Core.Models.User
        {
            Username = "admin",
            PasswordHash = hash,
            PasswordSalt = salt,
            MustChangePassword = true,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        var userRepo = (RssReader.Infrastructure.Sqlite.UserRepository)uow.Users;
        userRepo.Insert(user);

        // Write initial password file
        System.IO.File.WriteAllText(initialPwdFile,
            $"Initial admin password (please change after first login):\n\n{pwd}\n");
        try { System.IO.File.SetUnixFileMode(initialPwdFile,
            UnixFileMode.UserRead | UnixFileMode.UserWrite); } catch { }
    }
}