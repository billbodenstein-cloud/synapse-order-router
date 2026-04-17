using Microsoft.AspNetCore.Mvc;
using synapse_order_router.Models;
using synapse_order_router.Services.Interfaces;

namespace synapse_order_router.Controllers;

[ApiController]
[Route("api/suppliers")]
public sealed class SuppliersController : ControllerBase
{
    private readonly ISupplierDataService _supplierDataService;

    public SuppliersController(ISupplierDataService supplierDataService)
    {
        _supplierDataService = supplierDataService;
    }

    [HttpGet]
    public ActionResult<IReadOnlyList<Supplier>> GetAll()
    {
        return Ok(_supplierDataService.GetAll());
    }

    [HttpPut]
    public async Task<IActionResult> SaveAll([FromBody] List<Supplier> suppliers, CancellationToken cancellationToken)
    {
        await _supplierDataService.SaveAllAsync(suppliers, cancellationToken);
        return NoContent();
    }
}
