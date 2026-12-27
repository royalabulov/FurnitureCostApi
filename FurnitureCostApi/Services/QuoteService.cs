using FluentValidation;
using FluentValidation.Results;
using FurnitureCostApi.Contracts;
using FurnitureCostApi.Data;
using FurnitureCostApi.Models;
using Microsoft.EntityFrameworkCore;

namespace FurnitureCostApi.Services;

public class QuoteService(AppDbContext db, IValidator<CreateQuoteRequest> validator)
{
    public async Task<Quote> CreateAsync(CreateQuoteRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var materials = await LoadMaterialsAsync(request, cancellationToken);
        var errors = FindMaterialErrors(request, materials).ToList();
        if (errors.Count > 0)
            throw new ValidationException(errors);

        var quote = QuoteCalculator.Calculate(request, materials);
        quote.CreatedAtUtc = DateTime.UtcNow;

        db.Quotes.Add(quote);
        await db.SaveChangesAsync(cancellationToken);
        return quote;
    }

    public Task<Quote?> FindAsync(int id, CancellationToken cancellationToken)
        => db.Quotes.AsNoTracking()
            .Include(quote => quote.Lines.OrderBy(line => line.Id))
            .FirstOrDefaultAsync(quote => quote.Id == id, cancellationToken);

    public Task<List<QuoteSummary>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
        => db.Quotes
            .OrderByDescending(quote => quote.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(quote => new QuoteSummary(quote.Id, quote.ProductName, quote.CreatedAtUtc, quote.TotalCost, quote.SalePrice))
            .ToListAsync(cancellationToken);

    private Task<Dictionary<int, Material>> LoadMaterialsAsync(CreateQuoteRequest request, CancellationToken cancellationToken)
    {
        var ids = request.Parts.Select(part => part.MaterialId)
            .Concat((request.Hardware ?? []).Select(item => item.MaterialId))
            .ToHashSet();
        if (request.EdgeBandMaterialId is int edgeBandId)
            ids.Add(edgeBandId);

        return db.Materials.AsNoTracking()
            .Where(material => ids.Contains(material.Id))
            .ToDictionaryAsync(material => material.Id, cancellationToken);
    }

    private static IEnumerable<ValidationFailure> FindMaterialErrors(
        CreateQuoteRequest request, Dictionary<int, Material> materials)
    {
        for (var i = 0; i < request.Parts.Count; i++)
        {
            var part = request.Parts[i];
            if (!HasType(part.MaterialId, MaterialType.Sheet))
                yield return new($"Parts[{i}].MaterialId", $"Material {part.MaterialId} is not a saved sheet material.");
            else if (!FitsOnSheet(part, materials[part.MaterialId]))
                yield return new($"Parts[{i}]", $"'{part.Name}' does not fit on one sheet of {materials[part.MaterialId].Name}.");
        }

        for (var i = 0; i < (request.Hardware?.Count ?? 0); i++)
        {
            var id = request.Hardware![i].MaterialId;
            if (!HasType(id, MaterialType.Hardware))
                yield return new($"Hardware[{i}].MaterialId", $"Material {id} is not saved hardware.");
        }

        if (request.EdgeBandMaterialId is int edgeBandId && !HasType(edgeBandId, MaterialType.EdgeBand))
            yield return new(nameof(request.EdgeBandMaterialId), $"Material {edgeBandId} is not a saved edge band.");

        bool HasType(int id, MaterialType type) => materials.TryGetValue(id, out var material) && material.Type == type;
    }

    /// <summary>A part may be turned by 90 degrees.</summary>
    private static bool FitsOnSheet(PartRequest part, Material sheet)
        => Math.Min(part.WidthMm, part.LengthMm) <= Math.Min(sheet.SheetWidthMm!.Value, sheet.SheetLengthMm!.Value)
        && Math.Max(part.WidthMm, part.LengthMm) <= Math.Max(sheet.SheetWidthMm!.Value, sheet.SheetLengthMm!.Value);
}
