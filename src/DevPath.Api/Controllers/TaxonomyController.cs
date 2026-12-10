using System.Text.RegularExpressions;
using DevPath.Api.Middleware;
using DevPath.Core.DTOs;
using DevPath.Core.Entities;
using DevPath.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DevPath.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1")]
public class TaxonomyController(DevPathDbContext db) : ControllerBase
{
    [HttpGet("categories")]
    public async Task<ActionResult<List<CategoryDto>>> GetCategories(CancellationToken ct)
    {
        var items = await db.Categories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Slug, c.Description, c.Courses.Count))
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpPost("categories")]
    public async Task<ActionResult<CategoryDto>> CreateCategory([FromBody] CreateCategoryRequest req, CancellationToken ct)
    {
        var slug = ToSlug(req.Name);
        if (await db.Categories.AnyAsync(c => c.Slug == slug, ct))
            throw new DomainException($"Category '{req.Name}' already exists.", StatusCodes.Status409Conflict);

        var cat = new Category
        {
            Name = req.Name.Trim(),
            Slug = slug,
            Description = req.Description?.Trim() ?? string.Empty
        };
        db.Categories.Add(cat);
        await db.SaveChangesAsync(ct);
        return Created($"/api/v1/categories/{cat.Id}", new CategoryDto(cat.Id, cat.Name, cat.Slug, cat.Description, 0));
    }

    [HttpDelete("categories/{id:guid}")]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken ct)
    {
        var cat = await db.Categories.FindAsync([id], ct)
            ?? throw new KeyNotFoundException("Category not found.");
        if (await db.Courses.AnyAsync(c => c.CategoryId == id, ct))
            throw new DomainException("Cannot delete a category that is currently assigned to courses.", StatusCodes.Status409Conflict);
        db.Categories.Remove(cat);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("technologies")]
    public async Task<ActionResult<List<TechnologyDto>>> GetTechnologies(CancellationToken ct)
    {
        var items = await db.Technologies
            .AsNoTracking()
            .OrderBy(t => t.Kind).ThenBy(t => t.Name)
            .Select(t => new TechnologyDto(t.Id, t.Name, t.Kind, t.Description))
            .ToListAsync(ct);
        return Ok(items);
    }

    [HttpPost("technologies")]
    public async Task<ActionResult<TechnologyDto>> CreateTechnology([FromBody] CreateTechnologyRequest req, CancellationToken ct)
    {
        var name = req.Name.Trim();
        if (await db.Technologies.AnyAsync(t => t.Name == name && t.Kind == req.Kind, ct))
            throw new DomainException($"Technology '{name}' ({req.Kind}) already exists.", StatusCodes.Status409Conflict);

        var tech = new Technology
        {
            Name = name,
            Kind = req.Kind,
            Description = req.Description?.Trim() ?? string.Empty
        };
        db.Technologies.Add(tech);
        await db.SaveChangesAsync(ct);
        return Created($"/api/v1/technologies/{tech.Id}", new TechnologyDto(tech.Id, tech.Name, tech.Kind, tech.Description));
    }

    [HttpDelete("technologies/{id:guid}")]
    public async Task<IActionResult> DeleteTechnology(Guid id, CancellationToken ct)
    {
        var tech = await db.Technologies.FindAsync([id], ct)
            ?? throw new KeyNotFoundException("Technology not found.");
        db.Technologies.Remove(tech);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static string ToSlug(string input)
    {
        var s = input.Trim().ToLowerInvariant();
        s = Regex.Replace(s, @"[^a-z0-9]+", "-").Trim('-');
        return string.IsNullOrWhiteSpace(s) ? Guid.NewGuid().ToString("N")[..8] : s;
    }
}
