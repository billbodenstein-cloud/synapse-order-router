using synapse_order_router.Models;

namespace synapse_order_router.Services.Interfaces;

public interface IOrderRoutingService
{
    RouteResult Route(RouteOrderRequest request);
}
