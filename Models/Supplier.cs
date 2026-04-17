namespace synapse_order_router.Models;

public sealed class Supplier
{
    public required string SupplierId { get; init; }
    public required string SupplierName { get; init; }
    public required string ServiceZips { get; init; }
    public required List<string> ProductCategories { get; init; }
    public string? CustomerSatisfactionScore { get; init; }
    public required bool CanMailOrder { get; init; }
}
