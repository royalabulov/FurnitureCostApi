namespace FurnitureCostApi.Contracts;

public record QuoteSummary(int Id, string ProductName, DateTime CreatedAtUtc, decimal TotalCost, decimal SalePrice);
