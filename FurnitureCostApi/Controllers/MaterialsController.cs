using FluentValidation;
using FurnitureCostApi.Contracts;
using FurnitureCostApi.Data;
using FurnitureCostApi.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FurnitureCostApi.Controllers;

[ApiController]
[Route("api/materials")]
public class MaterialsController(AppDbContext db, IValidator<MaterialRequest> validator) : ControllerBase
{
    [HttpGet]
    public Task<List<Material>> List(CancellationToken cancellationToken)
        => db.Materials.AsNoTracking().OrderBy(material => material.Name).ToListAsync(cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Material>> Get(int id, CancellationToken cancellationToken)
        => await db.Materials.FindAsync([id], cancellationToken) is { } material ? material : NotFound();

    [HttpPost]
    public async Task<ActionResult<Material>> Create(MaterialRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var material = new Material { Name = request.Name };
        Apply(request, material);
        db.Materials.Add(material);
        await db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(Get), new { id = material.Id }, material);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, MaterialRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        if (await db.Materials.FindAsync([id], cancellationToken) is not { } material)
            return NotFound();

        Apply(request, material);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>Saved quotes keep their own copy of names and prices, so a used material can be deleted.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        => await db.Materials.Where(material => material.Id == id).ExecuteDeleteAsync(cancellationToken) == 1
            ? NoContent()
            : NotFound();

    private static void Apply(MaterialRequest request, Material material)
    {
        material.Name = request.Name;
        material.Type = request.Type;
        material.Price = request.Price;
        material.SheetWidthMm = request.SheetWidthMm;
        material.SheetLengthMm = request.SheetLengthMm;
    }
}
