using FurnitureCostApi.Contracts;
using FurnitureCostApi.Models;

namespace FurnitureCostApi.Services;

public static class QuoteCalculator
{
    private const decimal SquareMmPerSquareMetre = 1_000_000m;
    private const decimal MmPerMetre = 1_000m;

    /// <summary>
    /// Works out the cost lines, total cost and sale price.
    /// Every material used in <paramref name="request"/> must be in <paramref name="materials"/>.
    /// </summary>
    public static Quote Calculate(CreateQuoteRequest request, IReadOnlyDictionary<int, Material> materials)
    {
        var lines = new List<QuoteLine>();

        foreach (var parts in request.Parts.GroupBy(part => part.MaterialId))
            lines.Add(SheetLine(materials[parts.Key], parts, request.WastePercent));

        if (request.EdgeBandMaterialId is int edgeBandId)
            lines.Add(Line(materials[edgeBandId].Name, EdgeMetres(request.Parts), "m", materials[edgeBandId].Price));

        foreach (var items in (request.Hardware ?? []).GroupBy(item => item.MaterialId))
            lines.Add(Line(materials[items.Key].Name, items.Sum(item => item.Quantity), "pcs", materials[items.Key].Price));

        lines.Add(Line("Labour", request.LabourHours, "h", request.LabourRate));
        lines.RemoveAll(line => line.Quantity == 0);

        var totalCost = lines.Sum(line => line.Cost);

        return new Quote
        {
            ProductName = request.ProductName,
            WastePercent = request.WastePercent,
            MarkupPercent = request.MarkupPercent,
            Lines = lines,
            TotalCost = totalCost,
            SalePrice = RoundMoney(AddPercent(totalCost, request.MarkupPercent))
        };
    }

    private static QuoteLine SheetLine(Material sheet, IEnumerable<PartRequest> parts, decimal wastePercent)
    {
        var sheetArea = (decimal)sheet.SheetWidthMm!.Value * sheet.SheetLengthMm!.Value / SquareMmPerSquareMetre;
        var partsArea = parts.Sum(part => (decimal)part.WidthMm * part.LengthMm * part.Quantity) / SquareMmPerSquareMetre;
        var areaWithWaste = AddPercent(partsArea, wastePercent);

        var line = Line(sheet.Name, areaWithWaste, "m²", sheet.Price / sheetArea);
        line.EstimatedSheets = (int)Math.Ceiling(areaWithWaste / sheetArea);
        return line;
    }

    private static decimal EdgeMetres(IEnumerable<PartRequest> parts)
        => parts.Sum(part => part.Quantity *
            ((decimal)part.WidthMm * part.EdgedWidthSides + (decimal)part.LengthMm * part.EdgedLengthSides)) / MmPerMetre;

    private static QuoteLine Line(string description, decimal quantity, string unit, decimal unitPrice) => new()
    {
        Description = description,
        Quantity = quantity,
        Unit = unit,
        UnitPrice = decimal.Round(unitPrice, 4, MidpointRounding.AwayFromZero),
        Cost = RoundMoney(quantity * unitPrice)
    };

    private static decimal AddPercent(decimal value, decimal percent) => value * (1 + percent / 100);

    private static decimal RoundMoney(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}
