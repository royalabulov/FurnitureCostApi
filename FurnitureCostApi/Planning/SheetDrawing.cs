using System.Xml.Linq;
using FurnitureCostApi.Models;

namespace FurnitureCostApi.Planning;

/// <summary>
/// Draws a planned sheet as SVG, one unit per millimetre. The sheet lies on its side: its length runs from left to right.
/// The text is added through XElement, which escapes it, so a part name cannot add markup.
/// </summary>
public static class SheetDrawing
{
    private const int MarginMm = 170;
    private const double CharacterWidth = 0.6; // average, as a share of the font size

    private const string Style = """
        svg { background: #fff; font-family: Arial, sans-serif; }
        .sheet { fill: url(#waste); stroke: #333; stroke-width: 4; }
        .piece { fill: #f6e7cf; stroke: #333; stroke-width: 3; }
        text { fill: #222; text-anchor: middle; dominant-baseline: central; }
        .title { font-size: 56px; font-weight: bold; text-anchor: start; }
        .size { font-size: 48px; }
        .dimension { stroke: #555; stroke-width: 3; }
        """;

    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    public static string ToSvg(PlannedSheet sheet, string title)
    {
        int width = sheet.Format.LengthMm, height = sheet.Format.WidthMm;

        return new XElement(Svg + "svg",
            new XAttribute("viewBox", $"{-MarginMm} {-MarginMm} {width + 2 * MarginMm} {height + 2 * MarginMm}"),
            new XElement(Svg + "style", Style),
            new XElement(Svg + "defs",
                new XElement(Svg + "pattern",
                    new XAttribute("id", "waste"), new XAttribute("width", 24), new XAttribute("height", 24),
                    new XAttribute("patternUnits", "userSpaceOnUse"), new XAttribute("patternTransform", "rotate(45)"),
                    Rect(0, 0, 24, 24, null, new XAttribute("fill", "#fff")),
                    Rect(0, 0, 3, 24, null, new XAttribute("fill", "#bbb")))),
            new XElement(Svg + "text", new XAttribute("class", "title"), new XAttribute("x", 0), new XAttribute("y", -MarginMm / 2), title),
            Rect(0, 0, width, height, "sheet"),
            sheet.Layout.Pieces.Select(DrawPiece),
            DrawSheetSize(width, height)).ToString();
    }

    private static IEnumerable<XElement> DrawPiece(PlacedPiece piece)
    {
        int x = piece.Y, y = piece.X, width = piece.LengthMm, height = piece.WidthMm;
        var size = piece.Turned ? $"{piece.LengthMm} × {piece.WidthMm} (turned)" : $"{piece.WidthMm} × {piece.LengthMm}";

        yield return Rect(x, y, width, height, "piece");

        // Two lines of text along the longer side, as large as the piece allows.
        var characters = Math.Max(piece.Name.Length, size.Length) + 1;
        var fontSize = Math.Min(52, Math.Min(Math.Max(width, height) / (characters * CharacterWidth), Math.Min(width, height) / 2.6));
        var centre = FormattableString.Invariant($"translate({x + width / 2.0} {y + height / 2.0})") + (height > width ? " rotate(-90)" : "");

        yield return new XElement(Svg + "g",
            new XAttribute("transform", centre),
            new XAttribute("font-size", Math.Round(fontSize, 1)),
            new XElement(Svg + "text", new XAttribute("y", Math.Round(-0.6 * fontSize, 1)), piece.Name),
            new XElement(Svg + "text", new XAttribute("y", Math.Round(0.6 * fontSize, 1)), size));
    }

    private static IEnumerable<XElement> DrawSheetSize(int width, int height)
    {
        const int offset = 50, tick = 20;

        yield return Line(0, height + offset, width, height + offset);
        yield return Line(0, height + offset - tick, 0, height + offset + tick);
        yield return Line(width, height + offset - tick, width, height + offset + tick);
        yield return SizeText(width / 2, height + 2 * offset, width);

        yield return Line(-offset, 0, -offset, height);
        yield return Line(-offset - tick, 0, -offset + tick, 0);
        yield return Line(-offset - tick, height, -offset + tick, height);
        yield return SizeText(0, 0, height, new XAttribute("transform", $"translate({-2 * offset} {height / 2}) rotate(-90)"));
    }

    private static XElement SizeText(int x, int y, int sizeMm, XAttribute? extra = null)
        => new(Svg + "text", new XAttribute("class", "size"), new XAttribute("x", x), new XAttribute("y", y), extra, sizeMm);

    private static XElement Line(int x1, int y1, int x2, int y2)
        => new(Svg + "line", new XAttribute("class", "dimension"),
            new XAttribute("x1", x1), new XAttribute("y1", y1), new XAttribute("x2", x2), new XAttribute("y2", y2));

    private static XElement Rect(int x, int y, int width, int height, string? cssClass, XAttribute? extra = null)
        => new(Svg + "rect", cssClass is null ? null : new XAttribute("class", cssClass),
            new XAttribute("x", x), new XAttribute("y", y), new XAttribute("width", width), new XAttribute("height", height), extra);
}
