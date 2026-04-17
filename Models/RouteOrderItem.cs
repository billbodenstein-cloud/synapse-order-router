using System.Text.Json.Serialization;

namespace synapse_order_router.Models;

public sealed class RouteOrderItem
{
    [JsonPropertyName("product_code")]
    public required string ProductCode { get; init; }

    [JsonPropertyName("quantity")]
    public required int Quantity { get; init; }
}
