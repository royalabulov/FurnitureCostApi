using FurnitureCostApi.Contracts;
using FurnitureCostApi.Models;
using FurnitureCostApi.Planning;

namespace FurnitureCostApi.Tests;

public class ProductionPlannerTests
{
    private const int Laminate = 1;
    private const int EdgeBand = 2;
    private const int Screw = 3;
    private const int Plywood = 4;

    private static readonly List<Material> Materials =
    [
        new() { Id = Laminate, Name = "Laminate", Type = MaterialType.Sheet, Price = 90m, SheetWidthMm = 2070, SheetLengthMm = 2800, ThicknessMm = 16 },
        new() { Id = EdgeBand, Name = "Edge band", Type = MaterialType.EdgeBand, Price = 0.60m },
        new() { Id = Screw, Name = "Screw", Type = MaterialType.Hardware, Price = 0.50m },
        new() { Id = Plywood, Name = "Plywood", Type = MaterialType.Sheet, Price = 50m, SheetWidthMm = 1000, SheetLengthMm = 1000, ThicknessMm = 10 }
    ];

    private static readonly PlanInput Bookshelf = new(
        [
            new("Side", Laminate, 300, 1800, 2, EdgedWidthSides: 2, EdgedLengthSides: 2),
            new("Shelf", Laminate, 300, 800, 4, EdgedWidthSides: 2, EdgedLengthSides: 1),
            new("Back", Laminate, 800, 1450, 1)
        ],
        [new(Screw, 24)], EdgeBand, LabourHours: 3, LabourRate: 10, MarkupPercent: 30, new(KerfMm: 4, TrimMm: 10), Materials);

    [Fact]
    public void Bookshelf_cost_and_price_match_the_hand_calculation()
    {
        var result = Calculate(Bookshelf);

        Assert.Equal(
        [
            new("Laminate", 1, "sheet", 90m, 90m),
            new("Edge band", 14m, "m", 0.60m, 8.40m),
            new("Screw", 24, "pcs", 0.50m, 12m),
            new("Labour", 3, "h", 10m, 30m)
        ], result.CostLines);
        Assert.Equal(140.40m, result.TotalCost);
        Assert.Equal(182.52m, result.SalePrice);
    }

    [Fact]
    public void Waste_is_the_part_of_the_sheets_that_is_not_used()
        => Assert.Equal(44.8m, Calculate(Bookshelf).WastePercent); // 3.2 m² of parts from a 5.796 m² sheet

    [Fact]
    public void Every_copy_of_a_part_is_placed()
    {
        var sheet = Assert.Single(Calculate(Bookshelf).Sheets);

        Assert.Equal("Laminate", sheet.Material);
        Assert.Equal(7, sheet.Layout.Pieces.Count);
        Assert.Equal(4, sheet.Layout.Pieces.Count(piece => piece.Name == "Shelf"));
    }

    [Fact]
    public void Each_material_gets_its_own_sheets()
    {
        var result = Calculate(PartsOnly(
            new("Top", Plywood, 900, 900, 2), new("Leg", Laminate, 100, 1000, 4), new("Bottom", Plywood, 900, 900, 1)));

        Assert.Equal(["Plywood", "Plywood", "Plywood", "Laminate"], result.Sheets.Select(sheet => sheet.Material));
        Assert.Equal([new("Plywood", 3, "sheet", 50m, 150m), new("Laminate", 1, "sheet", 90m, 90m)], result.CostLines);
    }

    [Fact]
    public void Total_is_the_sum_of_the_rounded_lines()
    {
        // The edge band costs 0.105 and the labour 0.005. Adding them before rounding would give 0.11.
        var result = Calculate(PartsOnly(new PartRequest("Panel", Plywood, 175, 100, 1, EdgedWidthSides: 1))
            with
        { EdgeBandMaterialId = EdgeBand, LabourHours = 0.001m, LabourRate = 5 });

        Assert.Equal([50m, 0.11m, 0.01m], result.CostLines.Select(line => line.Cost));
        Assert.Equal(50.12m, result.TotalCost);
    }

    private static PlanInput PartsOnly(params PartRequest[] parts)
        => new([.. parts], [], null, 0, 0, 0, new(KerfMm: 4, TrimMm: 10), Materials);

    private static PlanResult Calculate(PlanInput input) => ProductionPlanner.Calculate(input, iterations: 200, default);
}
