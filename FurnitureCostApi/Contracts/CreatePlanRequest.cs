namespace FurnitureCostApi.Contracts;

/// <summary>A plan needs at least one cabinet or one part.</summary>
/// <param name="KerfMm">Width of the saw cut.</param>
/// <param name="TrimMm">Strip removed from every edge of a new sheet.</param>
public record CreatePlanRequest(
    string Name,
    List<CabinetRequest>? Cabinets,
    List<PartRequest>? Parts,
    List<HardwareRequest>? Hardware,
    int? EdgeBandMaterialId,
    decimal LabourHours,
    decimal LabourRate,
    decimal MarkupPercent,
    int KerfMm = 4,
    int TrimMm = 10);

/// <summary>A cabinet given by its outer size. Its parts are worked out from the board thickness.</summary>
/// <param name="BackMaterialId">Leave out for a cabinet without a back panel.</param>
public record CabinetRequest(
    string Name,
    int WidthMm,
    int HeightMm,
    int DepthMm,
    int BoardMaterialId,
    int? BackMaterialId = null,
    int Shelves = 0,
    int Doors = 0,
    int Quantity = 1);

/// <param name="LengthMm">Runs along the grain of the sheet.</param>
/// <param name="EdgedWidthSides">How many of the two width sides get edge band.</param>
/// <param name="EdgedLengthSides">How many of the two length sides get edge band.</param>
public record PartRequest(
    string Name,
    int MaterialId,
    int WidthMm,
    int LengthMm,
    int Quantity,
    int EdgedWidthSides = 0,
    int EdgedLengthSides = 0);

public record HardwareRequest(int MaterialId, int Quantity);
