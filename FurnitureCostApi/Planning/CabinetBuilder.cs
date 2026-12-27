using FurnitureCostApi.Contracts;

namespace FurnitureCostApi.Planning;

/// <summary>
/// Works out the parts of a frameless cabinet from its outer size. The top and bottom sit between the sides,
/// the back is fixed on from behind and the doors cover the front.
/// </summary>
public static class CabinetBuilder
{
    private const int DoorGapMm = 2;        // on every side of a door, so neighbouring doors are 4 mm apart
    private const int BackInsetMm = 2;      // keeps the back panel out of sight
    private const int ShelfPlayMm = 1;      // on both ends, so a shelf can be moved
    private const int ShelfSetbackMm = 20;  // leaves room for the hinges behind a door
    private const int SmallestSizeMm = 50;  // for a part and for the space between two shelves

    /// <summary>Returns null when the cabinet is too small for its boards, shelves or doors.</summary>
    public static List<PartRequest>? Build(CabinetRequest cabinet, int boardThicknessMm, int backThicknessMm)
    {
        var hasDoors = cabinet.Doors > 0;
        var bodyDepth = cabinet.DepthMm - backThicknessMm - (hasDoors ? boardThicknessMm : 0);
        var innerWidth = cabinet.WidthMm - 2 * boardThicknessMm;
        var shelfSpace = (cabinet.HeightMm - (cabinet.Shelves + 2) * boardThicknessMm) / (cabinet.Shelves + 1);

        var parts = new List<PartRequest>
        {
            Board("side", bodyDepth, cabinet.HeightMm, 2),
            Board("top/bottom", bodyDepth, innerWidth, 2)
        };

        if (cabinet.Shelves > 0)
            parts.Add(Board("shelf", bodyDepth - (hasDoors ? ShelfSetbackMm : 0), innerWidth - 2 * ShelfPlayMm, cabinet.Shelves));

        if (hasDoors)
            parts.Add(Board("door", cabinet.WidthMm / cabinet.Doors - 2 * DoorGapMm, cabinet.HeightMm - 2 * DoorGapMm, cabinet.Doors)
                with
            { EdgedWidthSides = 2, EdgedLengthSides = 2 });

        if (cabinet.BackMaterialId is int backMaterialId)
            parts.Add(new($"{cabinet.Name} back", backMaterialId,
                cabinet.WidthMm - 2 * BackInsetMm, cabinet.HeightMm - 2 * BackInsetMm, cabinet.Quantity));

        return shelfSpace < SmallestSizeMm || parts.Any(part => Math.Min(part.WidthMm, part.LengthMm) < SmallestSizeMm)
            ? null
            : parts;

        // Only the front edge of a body part is visible.
        PartRequest Board(string name, int width, int length, int perCabinet)
            => new($"{cabinet.Name} {name}", cabinet.BoardMaterialId, width, length, perCabinet * cabinet.Quantity, EdgedLengthSides: 1);
    }
}
