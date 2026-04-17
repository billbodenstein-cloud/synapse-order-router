using Microsoft.AspNetCore.Mvc;
using synapse_order_router.Models;
using synapse_order_router.Services.Interfaces;

namespace synapse_order_router.Controllers;

[ApiController]
[Route("api/route")]
public sealed class RouteController : ControllerBase
{
    private readonly IOrderRoutingService _orderRoutingService;

    public RouteController(IOrderRoutingService orderRoutingService)
    {
        _orderRoutingService = orderRoutingService;
    }

    [HttpPost]
    public ActionResult<RouteResult> RouteOrder([FromBody] RouteOrderRequest request)
    {
        var result = _orderRoutingService.Route(request);
        return Ok(result);
    }
}
