using FurnitureCostApi.Models;
using Microsoft.EntityFrameworkCore;

namespace FurnitureCostApi.Data;

public static class SampleData
{
    /// <summary>Adds a few materials to an empty database, so the API can be tried right away.</summary>
    public static async Task AddMaterialsAsync(AppDbContext db)
    {
        if (await db.Materials.AnyAsync())
            return;

        db.Materials.AddRange(
            new Material { Id = 1, Name = "Laminated board 16 mm", Type = MaterialType.Sheet, Price = 90m, SheetWidthMm = 2070, SheetLengthMm = 2800 },
            new Material { Id = 2, Name = "Edge band 0.4 mm", Type = MaterialType.EdgeBand, Price = 0.60m },
            new Material { Id = 3, Name = "Confirmat screw", Type = MaterialType.Hardware, Price = 0.50m });
        await db.SaveChangesAsync();
    }
}
