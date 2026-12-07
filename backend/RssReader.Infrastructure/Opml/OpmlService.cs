using System.Xml;
using System.Xml.Linq;
using RssReader.Core.Abstractions;
using RssReader.Core.Models;

namespace RssReader.Infrastructure.Opml;

public sealed class OpmlService : IOpmlService
{
    public string Export(IEnumerable<Category> categories, IEnumerable<Feed> feeds)
    {
        var doc = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement("opml", new XAttribute("version", "2.0"),
                new XElement("head",
                    new XElement("title", "RSS Reader Subscriptions"),
                    new XElement("dateCreated", DateTime.UtcNow.ToString("O"))),
                BuildBody(categories.Where(c => c.ParentId == null).ToList(), categories, feeds)));

        var settings = new XmlWriterSettings { Indent = true, Encoding = System.Text.Encoding.UTF8 };
        using var ms = new MemoryStream();
        using (var writer = XmlWriter.Create(ms, settings))
        {
            doc.WriteTo(writer);
        }
        return System.Text.Encoding.UTF8.GetString(ms.ToArray());
    }

    private static XElement BuildBody(
        List<Category> cats, IEnumerable<Category> allCategories, IEnumerable<Feed> allFeeds)
    {
        var body = new XElement("body");
        foreach (var cat in cats)
        {
            var outline = new XElement("outline",
                new XAttribute("text", cat.Name),
                new XAttribute("title", cat.Name));
            foreach (var feed in allFeeds.Where(f => f.CategoryId == cat.Id))
            {
                outline.Add(new XElement("outline",
                    new XAttribute("type", "rss"),
                    new XAttribute("text", feed.Title),
                    new XAttribute("title", feed.Title),
                    new XAttribute("xmlUrl", feed.Url),
                    new XAttribute("htmlUrl", feed.SiteUrl ?? "")));
            }
            var children = allCategories.Where(c => c.ParentId == cat.Id).ToList();
            if (children.Count > 0)
            {
                foreach (var item in BuildBody(children, allCategories, allFeeds).Elements())
                    outline.Add(item);
            }
            body.Add(outline);
        }
        // Uncategorized feeds
        foreach (var feed in allFeeds.Where(f => f.CategoryId == null))
        {
            body.Add(new XElement("outline",
                new XAttribute("type", "rss"),
                new XAttribute("text", feed.Title),
                new XAttribute("title", feed.Title),
                new XAttribute("xmlUrl", feed.Url),
                new XAttribute("htmlUrl", feed.SiteUrl ?? "")));
        }
        return body;
    }

    public (IReadOnlyList<Category> Categories, IReadOnlyList<Feed> Feeds) Import(string xml)
    {
        var doc = XDocument.Parse(xml);
        var root = doc.Root;
        if (root == null || root.Name.LocalName != "opml")
            throw new InvalidOperationException("Not a valid OPML document");

        var categories = new List<Category>();
        var feeds = new List<Feed>();
        var body = root.Element("body");
        if (body == null) return (categories, feeds);
        long order = 0;
        WalkOutline(body, null, ref order, categories, feeds);
        return (categories, feeds);
    }

    private static void WalkOutline(
        XElement parent, long? parentId, ref long order,
        List<Category> categories, List<Feed> feeds)
    {
        foreach (var outline in parent.Elements("outline"))
        {
            var xmlUrl = (string?)outline.Attribute("xmlUrl");
            var text = (string?)outline.Attribute("text") ?? (string?)outline.Attribute("title") ?? "";
            if (!string.IsNullOrWhiteSpace(xmlUrl))
            {
                feeds.Add(new Feed
                {
                    Url = xmlUrl,
                    Title = text,
                    SiteUrl = (string?)outline.Attribute("htmlUrl"),
                    PollIntervalMinutes = 15,
                    Enabled = true
                });
            }
            else
            {
                order++;
                var myOrder = order;
                categories.Add(new Category
                {
                    Name = text,
                    ParentId = parentId,
                    SortOrder = (int)order
                });
                WalkOutline(outline, myOrder, ref order, categories, feeds);
                continue;
            }
        }
    }
}