using System.Text.Json.Serialization;

namespace synapse_order_router.Models;

public sealed class RouteResult
{
    [JsonPropertyName("feasible")]
    public required bool Feasible { get; init; }

    [JsonPropertyName("routing")]
    public List<SupplierRoute>? Routing { get; init; }

    [JsonPropertyName("errors")]
    public List<string>? Errors { get; init; }
}

public sealed class SupplierRoute
{
    [JsonPropertyName("supplier_id")]
    public required string SupplierId { get; init; }

    [JsonPropertyName("supplier_name")]
    public required string SupplierName { get; init; }

    [JsonPropertyName("items")]
    public required List<RoutedItem> Items { get; init; }
}

public sealed class RoutedItem
{
    [JsonPropertyName("product_code")]
    public required string ProductCode { get; init; }

    [JsonPropertyName("quantity")]
    public required int Quantity { get; init; }

    [JsonPropertyName("category")]
    public required string Category { get; init; }

    [JsonPropertyName("fulfillment_mode")]
    public required string FulfillmentMode { get; init; }
}
