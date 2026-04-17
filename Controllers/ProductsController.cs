using Microsoft.AspNetCore.Mvc;
using synapse_order_router.Models;
using synapse_order_router.Services.Interfaces;

namespace synapse_order_router.Controllers;

[ApiController]
[Route("api/products")]
public sealed class ProductsController : ControllerBase
{
    private readonly IProductDataService _productDataService;

    public ProductsController(IProductDataService productDataService)
    {
        _productDataService = productDataService;
    }

    [HttpGet]
    public ActionResult<IReadOnlyList<Product>> GetAll()
    {
        return Ok(_productDataService.GetAll());
    }

    [HttpPut]
    public async Task<IActionResult> SaveAll([FromBody] List<Product> products, CancellationToken cancellationToken)
    {
        await _productDataService.SaveAllAsync(products, cancellationToken);
        return NoContent();
    }
}
