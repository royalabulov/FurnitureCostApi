using FurnitureCostApi.Models;
using FurnitureCostApi.Planning;

namespace FurnitureCostApi.Contracts;

public record PlanSummary(int Id, string Name, PlanStatus Status, DateTime CreatedAtUtc, DateTime? FinishedAtUtc);

/// <summary>The sheets, waste and prices are filled in when the status is Completed.</summary>
public record PlanDetails(
    int Id,
    string Name,
    PlanStatus Status,
    DateTime CreatedAtUtc,
    DateTime? FinishedAtUtc,
    List<PartRequest> Parts,
    List<SheetDetails>? Sheets,
    decimal? WastePercent,
    List<CostLine>? CostLines,
    decimal? TotalCost,
    decimal? SalePrice)
{
    public static PlanDetails From(ProductionPlan plan) => new(
        plan.Id, plan.Name, plan.Status, plan.CreatedAtUtc, plan.FinishedAtUtc, plan.Input.Parts,
        plan.Result?.Sheets.Select((sheet, index) => new SheetDetails(
            index + 1, sheet.Material, $"/api/plans/{plan.Id}/sheets/{index + 1}", sheet.Layout.Pieces, sheet.Layout.LargestOffcut)).ToList(),
        plan.Result?.WastePercent, plan.Result?.CostLines, plan.Result?.TotalCost, plan.Result?.SalePrice);
}

/// <param name="Drawing">Address of the SVG drawing.</param>
public record SheetDetails(int Number, string Material, string Drawing, IReadOnlyList<PlacedPiece> Pieces, Offcut? LargestOffcut);
