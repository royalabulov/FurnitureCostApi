namespace FurnitureCostApi.Models;

public enum MaterialType
{
    Sheet,
    EdgeBand,
    Hardware
}

public class Material
{
    public int Id { get; set; }

    public required string Name { get; set; }

    public MaterialType Type { get; set; }

    /// <summary>Price of one sheet, one metre of edge band or one piece of hardware.</summary>
    public decimal Price { get; set; }

    /// <summary>Only set for sheets.</summary>
    public int? SheetWidthMm { get; set; }

    /// <summary>Only set for sheets.</summary>
    public int? SheetLengthMm { get; set; }

    /// <summary>Only set for sheets.</summary>
    public int? ThicknessMm { get; set; }

    /// <summary>The grain runs along the sheet's length. Parts of such a sheet are never turned.</summary>
    public bool HasGrain { get; set; }
}
