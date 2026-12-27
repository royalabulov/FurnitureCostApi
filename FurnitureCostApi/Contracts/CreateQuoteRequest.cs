namespace FurnitureCostApi.Contracts;

public record CreateQuoteRequest(
    string ProductName,
    List<PartRequest> Parts,
    List<HardwareRequest>? Hardware,
    int? EdgeBandMaterialId,
    decimal WastePercent,
    decimal LabourHours,
    decimal LabourRate,
    decimal MarkupPercent);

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
