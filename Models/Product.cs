namespace synapse_order_router.Models;

public sealed class Product
{
    public required string ProductCode { get; init; }
    public required string ProductName { get; init; }
    public required string Category { get; init; }
}
