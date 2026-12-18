using Marketplace.Application.Catalog;
using Marketplace.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.WebAPI.Controllers;

public sealed partial class ProductsController
{
    [HttpGet("suggestions")]
    public async Task<ActionResult<List<ProductSummary>>> Suggestions(string? q, CancellationToken ct)
    {
        var term = q?.Trim().Normalize();
        if (term?.Any(char.IsControl) == true) return BadRequest();
        if (term is null || term.Length < 2 || term.Length > 256) return new List<ProductSummary>();
        var key = AppSearchKey(term);
        var matches = from p in Filter(new CatalogFilter { Keyword = term })
                      let name = AppDbContext.Translate(p.Name.ToLower(), Source, Target)
                      orderby name == key descending, name.StartsWith(key) descending, name.Contains(key) descending, p.Name, p.Id
                      select p;
        return await matches.Take(6).Summaries().ToListAsync(ct);
    }
}
