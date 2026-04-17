using synapse_order_router.Models;

namespace synapse_order_router.Services.Interfaces;

public interface ISupplierDataService
{
    IReadOnlyList<Supplier> GetAll();
    Task SaveAllAsync(IEnumerable<Supplier> suppliers, CancellationToken cancellationToken = default);
}
