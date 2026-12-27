namespace FurnitureCostApi.Planning;

/// <summary>The sheet's length runs along the grain. Pieces can only be turned when there is no grain.</summary>
public record SheetFormat(int WidthMm, int LengthMm, bool HasGrain);

/// <param name="KerfMm">Width of the saw cut, lost between two pieces.</param>
/// <param name="TrimMm">Strip removed from every edge of a new sheet.</param>
public record CutSettings(int KerfMm, int TrimMm);

public record Piece(string Name, int WidthMm, int LengthMm);

/// <summary>A piece on a sheet, measured from the sheet's corner. Width and length are as placed, after any turn.</summary>
public record PlacedPiece(string Name, int X, int Y, int WidthMm, int LengthMm, bool Turned);

public record Offcut(int X, int Y, int WidthMm, int LengthMm);

/// <param name="LargestOffcut">The biggest rectangle left over, if any.</param>
public record SheetLayout(IReadOnlyList<PlacedPiece> Pieces, Offcut? LargestOffcut);
