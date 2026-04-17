using System.Text.Json.Serialization;

namespace synapse_order_router.Models;

public sealed class RouteOrderRequest
{
    [JsonPropertyName("order_id")]
    public required string OrderId { get; init; }

    [JsonPropertyName("customer_zip")]
    public required string CustomerZip { get; init; }

    [JsonPropertyName("mail_order")]
    public required bool MailOrder { get; init; }

    [JsonPropertyName("items")]
    public required List<RouteOrderItem> Items { get; init; }

    [JsonPropertyName("priority")]
    public string Priority { get; init; } = "standard";

    [JsonPropertyName("notes")]
    public string? Notes { get; init; }
}
