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

        Material[] materials =
        [
            new() { Name = "Oak laminated board 16 mm", Type = MaterialType.Sheet, Price = 90m, SheetWidthMm = 2070, SheetLengthMm = 2800, ThicknessMm = 16, HasGrain = true },
            new() { Name = "HDF back panel 3 mm", Type = MaterialType.Sheet, Price = 25m, SheetWidthMm = 2070, SheetLengthMm = 2800, ThicknessMm = 3 },
            new() { Name = "Edge band 0.4 mm", Type = MaterialType.EdgeBand, Price = 0.60m },
            new() { Name = "Hinge", Type = MaterialType.Hardware, Price = 2.50m }
        ];

        // One by one, so the examples can rely on the numbers 1 to 4.
        foreach (var material in materials)
        {
            db.Materials.Add(material);
            await db.SaveChangesAsync();
        }
    }
}
