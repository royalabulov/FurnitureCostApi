using FurnitureCostApi.Models;

namespace FurnitureCostApi.Contracts;

/// <param name="Price">Price of one sheet, one metre of edge band or one piece of hardware.</param>
/// <param name="SheetWidthMm">Required for sheets, not allowed for other types.</param>
/// <param name="SheetLengthMm">Required for sheets, not allowed for other types.</param>
public record MaterialRequest(
    string Name,
    MaterialType Type,
    decimal Price,
    int? SheetWidthMm = null,
    int? SheetLengthMm = null);
