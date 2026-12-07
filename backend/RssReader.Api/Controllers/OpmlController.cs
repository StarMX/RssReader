using Microsoft.AspNetCore.Mvc;
using RssReader.Core.Abstractions;

namespace RssReader.Api.Controllers;

[ApiController]
[Route("api/opml")]
public sealed class OpmlController : ControllerBase
{
    private readonly IUnitOfWork _uow;
    private readonly IOpmlService _opml;
    public OpmlController(IUnitOfWork uow, IOpmlService opml)
    {
        _uow = uow;
        _opml = opml;
    }

    [HttpGet("export")]
    public IActionResult Export()
    {
        var xml = _opml.Export(_uow.Categories.List(), _uow.Feeds.List());
        return Content(xml, "text/x-opml; charset=utf-8");
    }

    [HttpPost("import")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> Import(IFormFile file, CancellationToken ct)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new { error = "file required" });
        string xml;
        using (var reader = new StreamReader(file.OpenReadStream()))
        {
            xml = await reader.ReadToEndAsync(ct);
        }
        var (cats, feeds) = _opml.Import(xml);
        int createdFeeds = 0;
        int createdCats = 0;
        var categoryMap = new Dictionary<string, long>();
        foreach (var c in cats)
        {
            var resolvedParent = c.ParentId.HasValue && categoryMap.TryGetValue(c.ParentId.Value.ToString(), out var pid)
                ? (long?)pid : c.ParentId;
            c.ParentId = resolvedParent;
            var id = _uow.Categories.Create(c);
            categoryMap[categoryMap.Count.ToString()] = id;
            c.Id = id;
            createdCats++;
        }
        foreach (var f in feeds)
        {
            if (_uow.Feeds.GetByUrl(f.Url) != null) continue;
            _uow.Feeds.Create(f);
            createdFeeds++;
        }
        return Ok(new { categoriesCreated = createdCats, feedsCreated = createdFeeds });
    }
}