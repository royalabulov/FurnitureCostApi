namespace FurnitureCostApi.Models;

/// <summary>
/// A saved calculation. It copies names and prices instead of referring to materials,
/// so later price changes do not affect it.
/// </summary>
public class Quote
{
    public int Id { get; set; }

    public required string ProductName { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public decimal WastePercent { get; set; }

    public decimal MarkupPercent { get; set; }

    public decimal TotalCost { get; set; }

    public decimal SalePrice { get; set; }

    public List<QuoteLine> Lines { get; set; } = [];
}

public class QuoteLine
{
    public int Id { get; set; }

    public required string Description { get; set; }

    public decimal Quantity { get; set; }

    public required string Unit { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal Cost { get; set; }

    /// <summary>Only set for sheet materials.</summary>
    public int? EstimatedSheets { get; set; }
}
