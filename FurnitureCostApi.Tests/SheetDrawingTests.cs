using System.Xml.Linq;
using FurnitureCostApi.Models;
using FurnitureCostApi.Planning;

namespace FurnitureCostApi.Tests;

public class SheetDrawingTests
{
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static readonly PlannedSheet Sheet = new(
        "Oak", new(2070, 2800, HasGrain: false),
        new([new("Side", 10, 10, 580, 2000, false), new("Shelf", 594, 10, 966, 560, true)], new(594, 574, 1466, 2216)));

    [Fact]
    public void Pieces_are_drawn_to_scale_with_the_sheet_lying_on_its_side()
    {
        var pieces = Draw(Sheet).Descendants(Svg + "rect").Where(rect => (string?)rect.Attribute("class") == "piece");

        Assert.Equal(
            [("10", "10", "2000", "580"), ("10", "594", "560", "966")],
            pieces.Select(r => (r.Attribute("x")!.Value, r.Attribute("y")!.Value, r.Attribute("width")!.Value, r.Attribute("height")!.Value)));
    }

    [Fact]
    public void Drawing_shows_names_and_sizes()
    {
        var texts = Draw(Sheet).Descendants(Svg + "text").Select(text => text.Value).ToList();

        Assert.Contains("Side", texts);
        Assert.Contains("580 × 2000", texts);
        Assert.Contains("560 × 966 (turned)", texts); // the size as ordered, not as placed
        Assert.Contains("2800", texts);
        Assert.Contains("2070", texts);
        Assert.Contains(texts, text => text.StartsWith("Wardrobe"));
    }

    [Fact]
    public void Names_cannot_add_markup_to_the_drawing()
    {
        var sheet = Sheet with { Layout = new([new("<script>alert(1)</script>", 10, 10, 580, 2000, false)], null) };

        var drawing = Draw(sheet);

        Assert.Empty(drawing.Descendants(Svg + "script"));
        Assert.Contains(drawing.Descendants(Svg + "text"), text => text.Value == "<script>alert(1)</script>");
    }

    private static XDocument Draw(PlannedSheet sheet) => XDocument.Parse(SheetDrawing.ToSvg(sheet, "Wardrobe"));
}
