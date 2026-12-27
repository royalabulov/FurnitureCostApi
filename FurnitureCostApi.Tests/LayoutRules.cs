using FurnitureCostApi.Planning;

namespace FurnitureCostApi.Tests;

/// <summary>Checks a layout against the rules of a panel saw, without using any code from the planner.</summary>
public static class LayoutRules
{
    public static void AssertCanBeCut(
        IReadOnlyList<SheetLayout> sheets, IReadOnlyList<Piece> pieces, SheetFormat format, CutSettings settings)
    {
        var placed = sheets.SelectMany(sheet => sheet.Pieces).ToList();
        Assert.Equal(
            pieces.Select(p => (p.Name, p.WidthMm, p.LengthMm)).Order(),
            placed.Select(p => p.Turned ? (p.Name, p.LengthMm, p.WidthMm) : (p.Name, p.WidthMm, p.LengthMm)).Order());

        if (format.HasGrain)
            Assert.DoesNotContain(placed, piece => piece.Turned);

        foreach (var sheet in sheets)
        {
            Assert.NotEmpty(sheet.Pieces);
            Assert.All(sheet.Pieces, piece => Assert.True(
                piece.X >= settings.TrimMm && piece.X + piece.WidthMm <= format.WidthMm - settings.TrimMm &&
                piece.Y >= settings.TrimMm && piece.Y + piece.LengthMm <= format.LengthMm - settings.TrimMm,
                $"{piece} is outside the usable part of the sheet."));

            var areas = sheet.Pieces.Select(p => new Area(p.X, p.Y, p.X + p.WidthMm, p.Y + p.LengthMm)).ToList();
            if (sheet.LargestOffcut is { } offcut)
                areas.Add(new(offcut.X, offcut.Y, offcut.X + offcut.WidthMm, offcut.Y + offcut.LengthMm));
            Assert.True(CanBeSeparated(areas, settings.KerfMm), "The pieces cannot be separated with edge-to-edge cuts.");
        }
    }

    /// <summary>
    /// A panel saw only cuts from edge to edge. Looks for such a cut, at least one kerf wide, and repeats on both halves.
    /// Taking the first cut found is enough: a cut never makes the remaining halves harder to separate.
    /// </summary>
    private static bool CanBeSeparated(List<Area> areas, int kerfMm)
    {
        if (areas.Count < 2)
            return true;

        return Split(areas, kerfMm, a => a.Left, a => a.Right) ?? Split(areas, kerfMm, a => a.Bottom, a => a.Top) ?? false;
    }

    private static bool? Split(List<Area> areas, int kerfMm, Func<Area, int> start, Func<Area, int> end)
    {
        var sorted = areas.OrderBy(start).ToList();
        var furthestEnd = int.MinValue;
        for (var i = 1; i < sorted.Count; i++)
        {
            furthestEnd = Math.Max(furthestEnd, end(sorted[i - 1]));
            if (start(sorted[i]) >= furthestEnd + kerfMm)
                return CanBeSeparated(sorted[..i], kerfMm) && CanBeSeparated(sorted[i..], kerfMm);
        }
        return null;
    }

    private record Area(int Left, int Bottom, int Right, int Top);
}
