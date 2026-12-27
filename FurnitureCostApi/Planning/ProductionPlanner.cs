using FurnitureCostApi.Contracts;
using FurnitureCostApi.Models;

namespace FurnitureCostApi.Planning;

/// <summary>Plans the sheets of every material and works out the cost from the sheets that are really needed.</summary>
public static class ProductionPlanner
{
    public static PlanResult Calculate(PlanInput input, int iterations, CancellationToken cancellationToken)
    {
        var materials = input.Materials.ToDictionary(material => material.Id);
        var sheets = new List<PlannedSheet>();
        var lines = new List<CostLine>();

        foreach (var parts in input.Parts.GroupBy(part => part.MaterialId))
        {
            var material = materials[parts.Key];
            var format = Format(material);
            var pieces = parts
                .SelectMany(part => Enumerable.Repeat(new Piece(part.Name, part.WidthMm, part.LengthMm), part.Quantity))
                .ToList();
            var layouts = CutPlanner.Plan(pieces, format, input.Cutting, iterations, cancellationToken);

            sheets.AddRange(layouts.Select(layout => new PlannedSheet(material.Name, format, layout)));
            lines.Add(Line(material.Name, layouts.Count, "sheet", material.Price));
        }

        if (input.EdgeBandMaterialId is int edgeBandId)
            lines.Add(Line(materials[edgeBandId].Name, EdgeMetres(input.Parts), "m", materials[edgeBandId].Price));

        foreach (var items in input.Hardware.GroupBy(item => item.MaterialId))
            lines.Add(Line(materials[items.Key].Name, items.Sum(item => item.Quantity), "pcs", materials[items.Key].Price));

        lines.Add(Line("Labour", input.LabourHours, "h", input.LabourRate));
        lines.RemoveAll(line => line.Quantity == 0);

        var totalCost = lines.Sum(line => line.Cost);
        return new(sheets, WastePercent(input.Parts, sheets), lines, totalCost, RoundMoney(totalCost * (1 + input.MarkupPercent / 100)));
    }

    public static SheetFormat Format(Material sheet) => new(sheet.SheetWidthMm!.Value, sheet.SheetLengthMm!.Value, sheet.HasGrain);

    private static decimal WastePercent(List<PartRequest> parts, List<PlannedSheet> sheets)
    {
        var partsArea = parts.Sum(part => (decimal)part.WidthMm * part.LengthMm * part.Quantity);
        var sheetsArea = sheets.Sum(sheet => (decimal)sheet.Format.WidthMm * sheet.Format.LengthMm);
        return decimal.Round(100 * (1 - partsArea / sheetsArea), 1, MidpointRounding.AwayFromZero);
    }

    private static decimal EdgeMetres(List<PartRequest> parts)
        => parts.Sum(part => part.Quantity *
            ((decimal)part.WidthMm * part.EdgedWidthSides + (decimal)part.LengthMm * part.EdgedLengthSides)) / 1_000m;

    private static CostLine Line(string description, decimal quantity, string unit, decimal unitPrice)
        => new(description, quantity, unit, unitPrice, RoundMoney(quantity * unitPrice));

    private static decimal RoundMoney(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
