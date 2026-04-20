# Synapse Order Router

ASP.NET Core Web API for routing DME orders using CSV-backed supplier and product reference data.

## Scope

This project includes:

- Supplier and product data models loaded from `data/suppliers.csv` and `data/products.csv`
- Header-based CSV mapping (including typo normalization, e.g. `suplier_name` mapped to `SupplierName`)
- Services that load data at startup and support full-list save operations back to CSV
- `POST /api/route` endpoint using request body modeled from `data/sample_orders.json`
- Basic controllers for reference data inspection and replacement
- Routing engine that optimizes for feasibility, consolidation, quality, and local preference

## Project Structure

- `Controllers/`
  - `RouteController.cs`
  - `SuppliersController.cs`
  - `ProductsController.cs`
- `Models/`
  - `Supplier.cs`
  - `Product.cs`
  - `RouteOrderRequest.cs`
  - `RouteOrderItem.cs`
  - `RouteResult.cs`
- `Services/`
  - `OrderRoutingService.cs`
  - `SupplierDataService.cs`
  - `ProductDataService.cs`
  - `Interfaces/`
- `Infrastructure/Csv/`
  - `CsvLineParser.cs`
- `data/`
  - `suppliers.csv`
  - `products.csv`
  - `sample_orders.json`

## Endpoints

- `GET /api/suppliers`
  - Returns all suppliers currently loaded in memory.
- `PUT /api/suppliers`
  - Replaces in-memory supplier list and persists to `data/suppliers.csv`.
- `GET /api/products`
  - Returns all products currently loaded in memory.
- `PUT /api/products`
  - Replaces in-memory product list and persists to `data/products.csv`.
- `POST /api/route`
  - Accepts an order request payload and returns a routing decision.
  - The `priority` field is optional and defaults to `standard` when omitted.

## Routing Priorities

The router evaluates options in this order:

1. Feasibility

- Supplier must support the requested product category.
- Supplier must either cover the ZIP locally or be eligible for mail order when `mail_order=true`.

2. Customer experience

- Prefer fewer shipments by consolidating items with the same supplier whenever possible.

3. Quality

- Prefer higher-rated suppliers and higher-rated supplier combinations.

4. Geographic preference

- When ratings are similar, prefer local fulfillment over mail order.

Current assumption:

- "Ratings are similar" is currently implemented as a score difference of at most 1.0.

## Running Locally

The service is configured for HTTP on localhost port 8000.

1. Restore dependencies:
   - `dotnet restore`
2. Build:
   - `dotnet build`
3. Run:
   - `dotnet run`

Swagger UI is available at:

- `http://localhost:8000/swagger`

## Running With Docker

Build the image from the repository root:

- `docker build -t synapse-order-router:latest .`

Run the container and map port 8000:

- `docker run --rm -p 8000:8000 synapse-order-router:latest`

The API and Swagger UI will be available at:

- `http://localhost:8000/swagger`

## Running Tests

The routing logic is covered by an xUnit test project under `tests/SynapseOrderRouter.Tests`.

1. Run all tests:

- `dotnet test tests/SynapseOrderRouter.Tests/SynapseOrderRouter.Tests.csproj`

2. Run tests with detailed console output:

- `dotnet test tests/SynapseOrderRouter.Tests/SynapseOrderRouter.Tests.csproj --logger "console;verbosity=detailed"`

The tests use the CSV and sample order files from `data/` to verify validation, routing feasibility, consolidation behavior, and local-versus-mail preference.

## Notes

- The CSV parser supports quoted values and embedded commas.
- It's unclear what a `service_zips` value of "00100-99999" would represent, so treated as meaning "mail-order only".
- Request JSON uses snake_case to match the sample orders file.
- Request `priority` is optional; missing values default to `standard`.
- Successful route responses include `feasible=true` and a `routing` array.
- Unsuccessful route responses include `feasible=false` and an `errors` array.
