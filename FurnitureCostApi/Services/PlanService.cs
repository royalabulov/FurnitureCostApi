using FluentValidation;
using FluentValidation.Results;
using FurnitureCostApi.Contracts;
using FurnitureCostApi.Data;
using FurnitureCostApi.Models;
using FurnitureCostApi.Planning;
using Microsoft.EntityFrameworkCore;

namespace FurnitureCostApi.Services;

public class PlanService(AppDbContext db, IValidator<CreatePlanRequest> validator)
{
    private const int MaxPieces = 2_000;

    /// <summary>Saves the plan for the workers. Everything that can be wrong with a request is found here, not later in the background.</summary>
    public async Task<ProductionPlan> CreateAsync(CreatePlanRequest request, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var plan = new ProductionPlan
        {
            Name = request.Name,
            CreatedAtUtc = DateTime.UtcNow,
            Input = CreateInput(request, await LoadMaterialsAsync(request, cancellationToken))
        };
        db.Plans.Add(plan);
        await db.SaveChangesAsync(cancellationToken);
        return plan;
    }

    public Task<ProductionPlan?> FindAsync(int id, CancellationToken cancellationToken)
        => db.Plans.AsNoTracking().FirstOrDefaultAsync(plan => plan.Id == id, cancellationToken);

    public Task<List<PlanSummary>> ListAsync(int page, int pageSize, CancellationToken cancellationToken)
        => db.Plans
            .OrderByDescending(plan => plan.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(plan => new PlanSummary(plan.Id, plan.Name, plan.Status, plan.CreatedAtUtc, plan.FinishedAtUtc))
            .ToListAsync(cancellationToken);

    private Task<Dictionary<int, Material>> LoadMaterialsAsync(CreatePlanRequest request, CancellationToken cancellationToken)
    {
        var ids = new HashSet<int?> { request.EdgeBandMaterialId };
        ids.UnionWith((request.Parts ?? []).Select(part => (int?)part.MaterialId));
        ids.UnionWith((request.Hardware ?? []).Select(item => (int?)item.MaterialId));
        ids.UnionWith((request.Cabinets ?? []).SelectMany(cabinet => new[] { cabinet.BoardMaterialId, cabinet.BackMaterialId }));

        return db.Materials.AsNoTracking()
            .Where(material => ids.Contains(material.Id))
            .ToDictionaryAsync(material => material.Id, cancellationToken);
    }

    private static PlanInput CreateInput(CreatePlanRequest request, Dictionary<int, Material> materials)
    {
        var errors = new List<ValidationFailure>();
        var cutting = new CutSettings(request.KerfMm, request.TrimMm);
        var parts = new List<PartRequest>();

        foreach (var (index, cabinet) in (request.Cabinets ?? []).Index())
            parts.AddRange(BuildCabinet(cabinet, $"Cabinets[{index}]"));

        foreach (var (index, part) in (request.Parts ?? []).Index())
        {
            if (CheckType(part.MaterialId, MaterialType.Sheet, $"Parts[{index}].MaterialId"))
                CheckSize(part, $"Parts[{index}]");
            parts.Add(part);
        }

        foreach (var (index, item) in (request.Hardware ?? []).Index())
            CheckType(item.MaterialId, MaterialType.Hardware, $"Hardware[{index}].MaterialId");

        if (request.EdgeBandMaterialId is int edgeBandId)
            CheckType(edgeBandId, MaterialType.EdgeBand, nameof(request.EdgeBandMaterialId));
        else if (parts.Any(part => part.EdgedWidthSides + part.EdgedLengthSides > 0))
            errors.Add(new(nameof(request.EdgeBandMaterialId), "Choose an edge band material, because some parts have edged sides."));

        var pieces = parts.Sum(part => part.Quantity);
        if (pieces > MaxPieces)
            errors.Add(new(nameof(request.Parts), $"A plan can have at most {MaxPieces} pieces. This one has {pieces}."));

        if (errors.Count > 0)
            throw new ValidationException(errors);

        return new(parts, request.Hardware ?? [], request.EdgeBandMaterialId, request.LabourHours, request.LabourRate,
            request.MarkupPercent, cutting, [.. materials.Values]);

        List<PartRequest> BuildCabinet(CabinetRequest cabinet, string field)
        {
            var boardIsValid = CheckType(cabinet.BoardMaterialId, MaterialType.Sheet, $"{field}.BoardMaterialId");
            var backIsValid = cabinet.BackMaterialId is not int backId || CheckType(backId, MaterialType.Sheet, $"{field}.BackMaterialId");
            if (!boardIsValid || !backIsValid)
                return [];

            var backThickness = cabinet.BackMaterialId is int id ? materials[id].ThicknessMm!.Value : 0;
            var cabinetParts = CabinetBuilder.Build(cabinet, materials[cabinet.BoardMaterialId].ThicknessMm!.Value, backThickness);
            if (cabinetParts is null)
            {
                errors.Add(new(field, $"'{cabinet.Name}' is too small for its boards, shelves or doors."));
                return [];
            }

            cabinetParts.ForEach(part => CheckSize(part, field));
            return cabinetParts;
        }

        bool CheckType(int id, MaterialType type, string field)
        {
            if (materials.TryGetValue(id, out var material) && material.Type == type)
                return true;
            errors.Add(new(field, $"There is no material {id} of type {type}."));
            return false;
        }

        void CheckSize(PartRequest part, string field)
        {
            var sheet = materials[part.MaterialId];
            if (!CutPlanner.Fits(part.WidthMm, part.LengthMm, ProductionPlanner.Format(sheet), cutting))
                errors.Add(new(field, $"'{part.Name}' ({part.WidthMm} × {part.LengthMm} mm) does not fit on one sheet of {sheet.Name}."));
        }
    }
}
