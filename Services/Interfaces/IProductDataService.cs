using synapse_order_router.Models;

namespace synapse_order_router.Services.Interfaces;

public interface IProductDataService
{
    IReadOnlyList<Product> GetAll();
    Task SaveAllAsync(IEnumerable<Product> products, CancellationToken cancellationToken = default);
}
