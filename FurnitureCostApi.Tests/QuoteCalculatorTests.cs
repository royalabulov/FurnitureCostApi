using FurnitureCostApi.Contracts;
using FurnitureCostApi.Models;
using FurnitureCostApi.Services;

namespace FurnitureCostApi.Tests;

public class QuoteCalculatorTests
{
    private const int Laminate = 1;
    private const int EdgeBand = 2;
    private const int Screw = 3;
    private const int Plywood = 4;

    private static readonly Dictionary<int, Material> Materials = new()
    {
        [Laminate] = new() { Id = Laminate, Name = "Laminate", Type = MaterialType.Sheet, Price = 90m, SheetWidthMm = 2070, SheetLengthMm = 2800 },
        [EdgeBand] = new() { Id = EdgeBand, Name = "Edge band", Type = MaterialType.EdgeBand, Price = 0.60m },
        [Screw] = new() { Id = Screw, Name = "Screw", Type = MaterialType.Hardware, Price = 0.50m },
        [Plywood] = new() { Id = Plywood, Name = "Plywood", Type = MaterialType.Sheet, Price = 50m, SheetWidthMm = 1000, SheetLengthMm = 1000 }
    };

    private static readonly CreateQuoteRequest Bookshelf = new(
        "Bookshelf",
        [
            new("Side", Laminate, 300, 1800, 2, EdgedWidthSides: 2, EdgedLengthSides: 2),
            new("Shelf", Laminate, 300, 800, 4, EdgedWidthSides: 2, EdgedLengthSides: 1),
            new("Back", Laminate, 800, 1450, 1)
        ],
        [new(Screw, 24)],
        EdgeBand,
        WastePercent: 15,
        LabourHours: 3,
        LabourRate: 10,
        MarkupPercent: 30);

    [Fact]
    public void Bookshelf_cost_and_price_match_the_hand_calculation()
    {
        var quote = QuoteCalculator.Calculate(Bookshelf, Materials);

        Assert.Equal([57.14m, 8.40m, 12.00m, 30.00m], quote.Lines.Select(line => line.Cost));
        Assert.Equal(107.54m, quote.TotalCost);
        Assert.Equal(139.80m, quote.SalePrice);
    }

    [Fact]
    public void Waste_is_added_to_the_sheet_area()
    {
        var line = QuoteCalculator.Calculate(Bookshelf, Materials).Lines[0];

        Assert.Equal(3.68m, line.Quantity); // 3.2 m² + 15%
        Assert.Equal("m²", line.Unit);
    }

    [Fact]
    public void Edge_band_length_counts_only_the_edged_sides()
    {
        var line = QuoteCalculator.Calculate(Bookshelf, Materials).Lines[1];

        Assert.Equal(14m, line.Quantity);
        Assert.Equal("m", line.Unit);
    }

    [Theory]
    [InlineData(2, 0, 2)]
    [InlineData(2, 1, 3)]
    public void Estimated_sheets_are_rounded_up(int fullSheetParts, int wastePercent, int expectedSheets)
    {
        var request = PlywoodOnly(new PartRequest("Panel", Plywood, 1000, 1000, fullSheetParts)) with { WastePercent = wastePercent };

        Assert.Equal(expectedSheets, QuoteCalculator.Calculate(request, Materials).Lines.Single().EstimatedSheets);
    }

    [Fact]
    public void Parts_of_the_same_material_share_one_line()
    {
        var request = PlywoodOnly(
            new PartRequest("Top", Plywood, 500, 1000, 1),
            new PartRequest("Leg", Laminate, 100, 1000, 4),
            new PartRequest("Bottom", Plywood, 500, 1000, 1));

        var lines = QuoteCalculator.Calculate(request, Materials).Lines;

        Assert.Equal(["Plywood", "Laminate"], lines.Select(line => line.Description));
        Assert.Equal(1m, lines[0].Quantity);
    }

    [Fact]
    public void Costs_that_are_not_used_get_no_line()
    {
        var quote = QuoteCalculator.Calculate(PlywoodOnly(new PartRequest("Panel", Plywood, 1000, 1000, 1)), Materials);

        Assert.Equal("Plywood", quote.Lines.Single().Description);
        Assert.Equal(50m, quote.TotalCost);
    }

    [Fact]
    public void Total_is_the_sum_of_the_rounded_lines()
    {
        // Both costs are 1.665. Adding them before rounding would give 3.33.
        var request = PlywoodOnly(new PartRequest("Panel", Plywood, 100, 333, 1)) with { LabourHours = 0.333m, LabourRate = 5 };

        var quote = QuoteCalculator.Calculate(request, Materials);

        Assert.Equal([1.67m, 1.67m], quote.Lines.Select(line => line.Cost));
        Assert.Equal(3.34m, quote.TotalCost);
    }

    private static CreateQuoteRequest PlywoodOnly(params PartRequest[] parts)
        => new("Test", [.. parts], null, null, WastePercent: 0, LabourHours: 0, LabourRate: 0, MarkupPercent: 0);
}
