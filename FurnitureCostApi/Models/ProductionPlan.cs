using FurnitureCostApi.Contracts;
using FurnitureCostApi.Planning;

namespace FurnitureCostApi.Models;

public enum PlanStatus
{
    Queued,
    Running,
    Completed,
    Cancelled,
    Failed
}

public class ProductionPlan
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public PlanStatus Status { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? FinishedAtUtc { get; set; }

    /// <summary>How many times a worker has started this plan. Also tells workers apart: only the latest one may save.</summary>
    public int Attempt { get; set; }

    /// <summary>A running plan whose worker has not extended this time is free to be picked up again.</summary>
    public DateTime? LeaseUntilUtc { get; set; }

    public required PlanInput Input { get; set; }

    public PlanResult? Result { get; set; }
}

/// <summary>
/// Everything needed to calculate a plan. It has its own copy of the materials,
/// so later price changes do not affect the plan.
/// </summary>
public record PlanInput(
    List<PartRequest> Parts,
    List<HardwareRequest> Hardware,
    int? EdgeBandMaterialId,
    decimal LabourHours,
    decimal LabourRate,
    decimal MarkupPercent,
    CutSettings Cutting,
    List<Material> Materials);

public record PlanResult(
    List<PlannedSheet> Sheets,
    decimal WastePercent,
    List<CostLine> CostLines,
    decimal TotalCost,
    decimal SalePrice);

public record PlannedSheet(string Material, SheetFormat Format, SheetLayout Layout);

public record CostLine(string Description, decimal Quantity, string Unit, decimal UnitPrice, decimal Cost);
