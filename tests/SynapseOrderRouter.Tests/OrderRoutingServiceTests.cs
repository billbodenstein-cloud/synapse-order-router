using System.Text.Json;
using synapse_order_router.Models;
using synapse_order_router.Services;
using synapse_order_router.Services.Interfaces;
using Xunit;

namespace SynapseOrderRouter.Tests;

public sealed class OrderRoutingServiceTests
{
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [Fact]
    public void DeserializingOrderWithoutPriorityDefaultsToStandard()
    {
        const string json = """
                                                        {
                                                            "order_id": "ORD-EXAMPLE",
                                                            "customer_zip": "10015",
                                                            "mail_order": false,
                                                            "items": [
                                                                { "product_code": "WC-STD-001", "quantity": 1 },
                                                                { "product_code": "OX-PORT-024", "quantity": 1 }
                                                            ]
                                                        }
                                                        """;

        var request = JsonSerializer.Deserialize<RouteOrderRequest>(json, _jsonOptions);

        Assert.NotNull(request);
        Assert.Equal("standard", request.Priority);
    }

    [Fact]
    public void ReturnsValidationErrorsForMissingItemsAndInvalidZip()
    {
        var service = CreateService();
        var request = new RouteOrderRequest
        {
            OrderId = "ORD-INVALID",
            CustomerZip = "ABCDE",
            MailOrder = false,
            Items = [],
            Notes = null
        };

        var result = service.Route(request);

        Assert.False(result.Feasible);
        Assert.NotNull(result.Errors);
        Assert.Contains("Order must include at least one line item.", result.Errors);
        Assert.Contains("Order must include a valid customer_zip.", result.Errors);
        Assert.Null(result.Routing);
    }

    [Fact]
    public void PrefersSingleSupplierWhenOneCanCoverEntireOrder()
    {
        var service = CreateService();
        var request = new RouteOrderRequest
        {
            OrderId = "ORD-CONSOLIDATE",
            CustomerZip = "00007",
            MailOrder = false,
            Items =
            [
                new RouteOrderItem { ProductCode = "WC-STD-001", Quantity = 1 },
                new RouteOrderItem { ProductCode = "CN-STD-063", Quantity = 1 },
                new RouteOrderItem { ProductCode = "WK-STD-009", Quantity = 1 }
            ],
            Notes = null
        };

        var result = service.Route(request);

        Assert.True(result.Feasible);
        var route = Assert.Single(result.Routing!);
        Assert.Equal("SUP-T007", route.SupplierId);
        Assert.Equal(3, route.Items.Count);
        Assert.All(route.Items, item => Assert.Equal("local", item.FulfillmentMode));
    }

    [Fact]
    public void PrefersLocalSupplierOverMailWhenRatingsAreSimilar()
    {
        var service = CreateService();
        var request = new RouteOrderRequest
        {
            OrderId = "ORD-LOCAL-PREF",
            CustomerZip = "00005",
            MailOrder = true,
            Items =
            [
                new RouteOrderItem { ProductCode = "WK-STD-009", Quantity = 1 }
            ],
            Notes = null
        };

        var result = service.Route(request);

        Assert.True(result.Feasible);
        var route = Assert.Single(result.Routing!);
        Assert.Equal("SUP-T005", route.SupplierId);
        Assert.Equal("local", Assert.Single(route.Items).FulfillmentMode);
    }

    [Fact]
    public void UsesMultipleSuppliersWhenNoSingleSupplierCanCoverAllItems()
    {
        var products = new List<Product>
        {
            new() { ProductCode = "WC-STD-001", ProductName = "Standard Wheelchair", Category = "wheelchair" },
            new() { ProductCode = "CP-STD-031", ProductName = "CPAP Machine", Category = "CPAP" }
        };

        var suppliers = new List<Supplier>
        {
            new()
            {
                SupplierId = "SUP-MULTI-001",
                SupplierName = "Wheelchair Local Supplier",
                ServiceZips = "10015",
                ProductCategories = ["wheelchair"],
                CustomerSatisfactionScore = "9",
                CanMailOrder = false
            },
            new()
            {
                SupplierId = "SUP-MULTI-002",
                SupplierName = "CPAP Local Supplier",
                ServiceZips = "10015",
                ProductCategories = ["CPAP"],
                CustomerSatisfactionScore = "8",
                CanMailOrder = false
            }
        };

        var service = new OrderRoutingService(
            new StubSupplierDataService(suppliers),
            new StubProductDataService(products));

        var request = new RouteOrderRequest
        {
            OrderId = "ORD-MULTI-001",
            CustomerZip = "10015",
            MailOrder = false,
            Items =
            [
                new RouteOrderItem { ProductCode = "WC-STD-001", Quantity = 1 },
                new RouteOrderItem { ProductCode = "CP-STD-031", Quantity = 1 }
            ]
        };

        var result = service.Route(request);

        Assert.True(result.Feasible);
        Assert.NotNull(result.Routing);
        Assert.True(result.Routing!.Count > 1);
        Assert.Contains(result.Routing, route => route.SupplierId == "SUP-MULTI-001");
        Assert.Contains(result.Routing, route => route.SupplierId == "SUP-MULTI-002");
    }

    [Fact]
    public void Treats00100To99999AsMailOnlyNotLocalCoverage()
    {
        var products = new List<Product>
        {
            new() { ProductCode = "WC-STD-001", ProductName = "Standard Wheelchair", Category = "wheelchair" }
        };

        var suppliers = new List<Supplier>
        {
            new()
            {
                SupplierId = "SUP-MAIL-ONLY",
                SupplierName = "Mail Only Supplier",
                ServiceZips = "00100-99999",
                ProductCategories = ["wheelchair"],
                CustomerSatisfactionScore = "9",
                CanMailOrder = true
            }
        };

        var service = new OrderRoutingService(
            new StubSupplierDataService(suppliers),
            new StubProductDataService(products));

        var requestLocalOnly = new RouteOrderRequest
        {
            OrderId = "ORD-MAIL-MARKER-LOCAL",
            CustomerZip = "10015",
            MailOrder = false,
            Items =
            [
                new RouteOrderItem { ProductCode = "WC-STD-001", Quantity = 1 }
            ]
        };

        var localOnlyResult = service.Route(requestLocalOnly);
        Assert.False(localOnlyResult.Feasible);

        var requestMailAllowed = new RouteOrderRequest
        {
            OrderId = "ORD-MAIL-MARKER-MAIL",
            CustomerZip = "10015",
            MailOrder = true,
            Items =
            [
                new RouteOrderItem { ProductCode = "WC-STD-001", Quantity = 1 }
            ]
        };

        var mailAllowedResult = service.Route(requestMailAllowed);
        Assert.True(mailAllowedResult.Feasible);
        var route = Assert.Single(mailAllowedResult.Routing!);
        Assert.Equal("SUP-MAIL-ONLY", route.SupplierId);
        Assert.Equal("mail", Assert.Single(route.Items).FulfillmentMode);
    }

    [Fact]
    public void SampleOrdersAreFeasibleAgainstCurrentCsvData()
    {
        var service = CreateService();
        var sampleOrders = LoadSampleOrders();

        foreach (var order in sampleOrders)
        {
            var result = service.Route(order);

            Assert.True(result.Feasible, $"Expected {order.OrderId} to be feasible.");
            Assert.NotNull(result.Routing);
            Assert.NotEmpty(result.Routing!);

            var routedItems = result.Routing!
                .SelectMany(route => route.Items)
                .ToList();

            Assert.Equal(order.Items.Count, routedItems.Count);

            foreach (var requestItem in order.Items)
            {
                Assert.Contains(routedItems, routedItem =>
                    string.Equals(routedItem.ProductCode, requestItem.ProductCode, StringComparison.OrdinalIgnoreCase) &&
                    routedItem.Quantity == requestItem.Quantity);
            }
        }
    }

    private OrderRoutingService CreateService()
    {
        var environment = new TestHostEnvironment();
        var supplierService = new SupplierDataService(environment);
        var productService = new ProductDataService(environment);
        return new OrderRoutingService(supplierService, productService);
    }

    private IReadOnlyList<RouteOrderRequest> LoadSampleOrders()
    {
        var filePath = Path.Combine(AppContext.BaseDirectory, "data", "sample_orders.json");
        var json = File.ReadAllText(filePath);
        return JsonSerializer.Deserialize<List<RouteOrderRequest>>(json, _jsonOptions)
            ?? throw new InvalidOperationException("Failed to load sample orders for tests.");
    }

    private sealed class StubSupplierDataService : ISupplierDataService
    {
        private readonly IReadOnlyList<Supplier> _suppliers;

        public StubSupplierDataService(IReadOnlyList<Supplier> suppliers)
        {
            _suppliers = suppliers;
        }

        public IReadOnlyList<Supplier> GetAll() => _suppliers;

        public Task SaveAllAsync(IEnumerable<Supplier> suppliers, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class StubProductDataService : IProductDataService
    {
        private readonly IReadOnlyList<Product> _products;

        public StubProductDataService(IReadOnlyList<Product> products)
        {
            _products = products;
        }

        public IReadOnlyList<Product> GetAll() => _products;

        public Task SaveAllAsync(IEnumerable<Product> products, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }
}