using System.Net.Http.Headers;
using System.Xml.Linq;
using RssReader.Core.Abstractions;

namespace RssReader.Infrastructure.Rss;

public sealed class RssFetcher : IRssFetcher
{
    private readonly HttpClient _http;

    public RssFetcher(HttpClient http)
    {
        _http = http;
        _http.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("RssReader", "1.0"));
        _http.Timeout = TimeSpan.FromSeconds(30);
    }

    public async Task<FetchedFeed?> FetchAsync(string url, string? etag, string? lastModified, CancellationToken ct, bool force = false)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            // Conditional GET: ask the upstream whether the resource changed.
            // force=true skips validators (user explicitly requested a real fetch).
            if (!force)
            {
                if (!string.IsNullOrEmpty(etag))
                    req.Headers.IfNoneMatch.Add(new EntityTagHeaderValue(etag));
                if (!string.IsNullOrEmpty(lastModified))
                    req.Headers.IfModifiedSince = DateTimeOffset.TryParse(lastModified, out var lm) ? lm : null;
            }

            using var response = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            // 304 Not Modified - upstream has confirmed nothing changed
            if (response.StatusCode == System.Net.HttpStatusCode.NotModified)
                return null;

            response.EnsureSuccessStatusCode();

            // Capture validators for next round-trip
            var newEtag = response.Headers.ETag?.Tag;
            var newLastModified = response.Content.Headers.LastModified?.ToString("R");

            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var feed = ParseFeed(stream, url);
            if (feed == null) return null;
            return feed with { ETag = newEtag, LastModified = newLastModified };
        }
        catch
        {
            return null;
        }
    }

    public async Task<string?> DiscoverFeedUrlAsync(string pageUrl, CancellationToken ct)
    {
        try
        {
            using var response = await _http.GetAsync(pageUrl, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode) return null;
            var html = await response.Content.ReadAsStringAsync(ct);
            return ScanForFeedLink(html, pageUrl);
        }
        catch
        {
            return null;
        }
    }

    private static string? ScanForFeedLink(string html, string baseUrl)
    {
        var baseUri = new Uri(baseUrl);
        var types = new[] { "application/rss+xml", "application/atom+xml", "application/xml", "text/xml" };
        int idx = 0;
        while (idx < html.Length)
        {
            int linkIdx = html.IndexOf("<link", idx, StringComparison.OrdinalIgnoreCase);
            if (linkIdx < 0) break;
            int endIdx = html.IndexOf('>', linkIdx);
            if (endIdx < 0) break;
            var tag = html.Substring(linkIdx, endIdx - linkIdx + 1);

            string? type = Extract(tag, "type");
            string? rel = Extract(tag, "rel");
            string? href = Extract(tag, "href");
            if (href != null && rel != null &&
                rel.Equals("alternate", StringComparison.OrdinalIgnoreCase) &&
                type != null && Array.IndexOf(types, type) >= 0)
            {
                return new Uri(baseUri, href).ToString();
            }
            idx = endIdx + 1;
        }
        return null;
    }

    private static string? Extract(string tag, string attr)
    {
        int a = tag.IndexOf(attr + "=", StringComparison.OrdinalIgnoreCase);
        if (a < 0) return null;
        int start = a + attr.Length + 1;
        if (start >= tag.Length) return null;
        char quote = tag[start];
        if (quote != '"' && quote != '\'') return null;
        int end = tag.IndexOf(quote, start + 1);
        if (end < 0) return null;
        return tag.Substring(start + 1, end - start - 1);
    }

    private static FetchedFeed? ParseFeed(Stream stream, string sourceUrl)
    {
        try
        {
            var settings = new System.Xml.XmlReaderSettings
            {
                DtdProcessing = System.Xml.DtdProcessing.Ignore,
                XmlResolver = null,
                IgnoreWhitespace = true,
                Async = true
            };
            using var reader = System.Xml.XmlReader.Create(stream, settings);
            var doc = XDocument.Load(reader, LoadOptions.None);
            return ReadFeed(doc, sourceUrl);
        }
        catch
        {
            return null;
        }
    }

    private static FetchedFeed? ReadFeed(XDocument doc, string sourceUrl)
    {
        if (doc.Root == null) return null;
        XElement? channel;
        bool isAtom = doc.Root.Name.LocalName.Equals("feed", StringComparison.OrdinalIgnoreCase);

        if (isAtom)
        {
            channel = doc.Root;
        }
        else if (doc.Root.Name.LocalName.Equals("rss", StringComparison.OrdinalIgnoreCase))
        {
            channel = doc.Root.Element("channel");
        }
        else
        {
            return null;
        }

        if (channel == null) return null;

        var title = ChildText(channel, "title");
        var description = ChildText(channel, "description") ?? ChildText(channel, "subtitle");
        var siteUrl = ChildText(channel, "link");
        if (isAtom)
        {
            var atomLinks = channel.Elements()
                .Where(e => e.Name.LocalName == "link")
                .Select(e => new
                {
                    Href = (string?)e.Attribute("href"),
                    Rel = (string?)e.Attribute("rel") ?? "alternate"
                })
                .Where(l => !string.IsNullOrEmpty(l.Href))
                .ToList();

            var altLink = atomLinks.FirstOrDefault(l => l.Rel == "alternate");
            if (altLink != null) siteUrl = altLink.Href;
            else
            {
                var anyLink = atomLinks.FirstOrDefault();
                if (anyLink != null) siteUrl = anyLink.Href;
            }
        }

        var articles = new List<FetchedArticle>();
        if (isAtom)
        {
            foreach (var entry in channel.Elements().Where(e => e.Name.LocalName == "entry"))
            {
                var a = ReadAtomEntry(entry);
                if (a != null) articles.Add(a);
            }
        }
        else
        {
            foreach (var item in channel.Elements("item"))
            {
                var a = ReadRssItem(item);
                if (a != null) articles.Add(a);
            }
        }

        return new FetchedFeed(
            (title?.Trim() ?? "Untitled"),
            description?.Trim(),
            ResolveAbsolute(siteUrl?.Trim(), sourceUrl),
            articles);
    }

    private static string? ResolveAbsolute(string? maybeRelative, string baseUrl)
    {
        if (string.IsNullOrEmpty(maybeRelative)) return null;
        if (Uri.TryCreate(maybeRelative, UriKind.Absolute, out var abs)
            && (abs.Scheme == Uri.UriSchemeHttp || abs.Scheme == Uri.UriSchemeHttps))
            return abs.ToString();
        if (Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri)
            && (baseUri.Scheme == Uri.UriSchemeHttp || baseUri.Scheme == Uri.UriSchemeHttps)
            && Uri.TryCreate(baseUri, maybeRelative, out var combined))
            return combined.ToString();
        return null;
    }

    private static string? ChildText(XElement parent, string localName)
        => parent.Elements().FirstOrDefault(e => e.Name.LocalName == localName)?.Value;

    private static FetchedArticle? ReadRssItem(XElement item)
    {
        var itemTitle = ChildText(item, "title");
        if (string.IsNullOrWhiteSpace(itemTitle)) return null;
        var link = ChildText(item, "link");
        var guid = ChildText(item, "guid");
        var author = ChildText(item, "creator") ?? ChildText(item, "author");
        var desc = ChildText(item, "description");
        var content = ChildText(item, "encoded") ?? ChildText(item, "content");
        var pubText = ChildText(item, "pubDate") ?? ChildText(item, "date");
        DateTime? pubDate = null;
        if (!string.IsNullOrEmpty(pubText) && DateTimeOffset.TryParse(pubText, out var dto))
            pubDate = dto.UtcDateTime;

        return new FetchedArticle(
            guid ?? link,
            link,
            itemTitle.Trim(),
            author?.Trim(),
            StripHtmlFragment(desc ?? string.Empty, 4096),
            TruncateHtml(content, 64 * 1024),
            pubDate);
    }

    private static FetchedArticle? ReadAtomEntry(XElement entry)
    {
        var title = ChildText(entry, "title");
        if (string.IsNullOrWhiteSpace(title)) return null;
        var id = ChildText(entry, "id");
        var link = entry.Elements()
            .Where(e => e.Name.LocalName == "link")
            .Select(e => (string?)e.Attribute("href"))
            .FirstOrDefault(h => !string.IsNullOrEmpty(h));
        var author = ChildText(entry, "name") ?? ChildText(entry, "author");
        var summary = ChildText(entry, "summary");
        var content = ChildText(entry, "content");
        var pubText = ChildText(entry, "published") ?? ChildText(entry, "updated");
        DateTime? pubDate = null;
        if (!string.IsNullOrEmpty(pubText) && DateTimeOffset.TryParse(pubText, out var dto))
            pubDate = dto.UtcDateTime;

        return new FetchedArticle(
            id ?? link,
            link,
            title.Trim(),
            author?.Trim(),
            StripHtmlFragment(summary ?? string.Empty, 4096),
            TruncateHtml(content, 64 * 1024),
            pubDate);
    }

    private static string TruncateHtml(string? html, int maxBytes)
    {
        if (string.IsNullOrEmpty(html)) return string.Empty;
        if (html.Length <= maxBytes) return html;
        return html[..maxBytes];
    }

    private static string StripHtmlFragment(string html, int max)
    {
        if (string.IsNullOrEmpty(html)) return string.Empty;
        var sb = new System.Text.StringBuilder(html.Length);
        bool inTag = false;
        foreach (var ch in html)
        {
            if (ch == '<') inTag = true;
            else if (ch == '>') inTag = false;
            else if (!inTag) sb.Append(ch);
            if (sb.Length >= max) break;
        }
        return sb.ToString();
    }
}