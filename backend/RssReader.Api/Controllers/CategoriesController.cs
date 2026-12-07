using Microsoft.AspNetCore.Mvc;
using RssReader.Core.Abstractions;
using RssReader.Core.Models;

namespace RssReader.Api.Controllers;

[ApiController]
[Route("api/categories")]
public sealed class CategoriesController : ControllerBase
{
    private readonly IUnitOfWork _uow;
    public CategoriesController(IUnitOfWork uow) => _uow = uow;

    public sealed record CategoryDto(long Id, string Name, long? ParentId, int SortOrder);
    public sealed record CreateCategoryRequest(string Name, long? ParentId, int? SortOrder);
    public sealed record UpdateCategoryRequest(string Name, long? ParentId, int? SortOrder);

    [HttpGet]
    public IActionResult List()
    {
        var list = _uow.Categories.List().Select(c => new CategoryDto(c.Id, c.Name, c.ParentId, c.SortOrder));
        return Ok(list);
    }

    [HttpPost]
    public IActionResult Create([FromBody] CreateCategoryRequest req)
    {
        if (string.IsNullOrWhiteSpace(req?.Name))
            return BadRequest(new { error = "name required" });
        if (req.Name.Length > 100)
            return BadRequest(new { error = "name too long" });

        var cat = new Category
        {
            Name = req.Name.Trim(),
            ParentId = req.ParentId,
            SortOrder = req.SortOrder ?? 0
        };
        var id = _uow.Categories.Create(cat);
        cat.Id = id;
        return CreatedAtAction(nameof(List), new CategoryDto(cat.Id, cat.Name, cat.ParentId, cat.SortOrder));
    }

    [HttpPut("{id:long}")]
    public IActionResult Update(long id, [FromBody] UpdateCategoryRequest req)
    {
        var cat = _uow.Categories.Get(id);
        if (cat == null) return NotFound();
        cat.Name = req.Name?.Trim() ?? cat.Name;
        cat.ParentId = req.ParentId;
        cat.SortOrder = req.SortOrder ?? cat.SortOrder;
        _uow.Categories.Update(cat);
        return NoContent();
    }

    [HttpDelete("{id:long}")]
    public IActionResult Delete(long id)
    {
        var cat = _uow.Categories.Get(id);
        if (cat == null) return NotFound();
        if (_uow.Categories.HasFeeds(id))
            return Conflict(new { error = "category has feeds" });
        _uow.Categories.Delete(id);
        return NoContent();
    }
}