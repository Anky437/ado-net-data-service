# Custom ADO.NET Data Service with Caching and Web API Endpoints

An ASP.NET Core Web API project demonstrating ADO.NET connected and disconnected data access, parameterized SQL CRUD operations, transaction handling across multiple tables, and configurable in-memory caching.

## Verified project results

- .NET SDK **10.0.401**; `dotnet restore` completed successfully.
- `dotnet build` succeeded with **0 warnings and 0 errors**.
- SQL Server LocalDB database `AdoNetDataServiceDb` created with eight sample products.
- Connected and disconnected product endpoints returned `200 OK`.
- The connected product-list endpoint returned `X-Cache: HIT` on a cache hit.
- Product create, read, update, and delete operations were exercised through Swagger.
- A successful order returned `201 Created`, Order ID `1`, and a total of **₹3,697**.
- An insufficient-stock order returned `400 Bad Request`; SQL verification confirmed no failed order or order items were persisted and stock remained unchanged.

## Technology stack

- C# / .NET 10
- ASP.NET Core Web API controllers
- ADO.NET with `Microsoft.Data.SqlClient` 8.0.0
- SQL Server LocalDB
- `SqlDataReader` for connected retrieval
- `SqlDataAdapter` and `DataSet` for disconnected retrieval
- `SqlTransaction` for atomic order creation
- `IMemoryCache` with configurable absolute expiration
- Swagger / OpenAPI for API testing

## Project structure

```text
AdoNetDataService/
├── Controllers/
│   ├── OrdersController.cs
│   └── ProductsController.cs
├── Data/
│   ├── OrderRepository.cs
│   ├── ProductRepository.cs
│   └── SqlConnectionFactory.cs
├── Database/
│   ├── 01_CreateDatabase.sql
│   └── 02_VerifyTransactionRollback.sql
├── Models/
│   ├── CreateOrderRequest.cs
│   ├── OrderResponse.cs
│   ├── Product.cs
│   └── ProductWriteRequest.cs
├── Options/
│   └── CacheSettings.cs
├── Properties/
│   └── launchSettings.json
├── evidence/
├── AdoNetDataService.http
├── AdoNetDataService.csproj
├── appsettings.json
├── PROJECT_REPORT.md
└── Program.cs
```

## Requirements

1. .NET 10 SDK.
2. SQL Server LocalDB or SQL Server Express.
3. Visual Studio Code with the Microsoft SQL Server (`mssql`) extension, or another SQL query client.

## Run locally

### 1. Start LocalDB

```powershell
sqllocaldb start MSSQLLocalDB
sqllocaldb info MSSQLLocalDB
```

### 2. Create the database

Connect to `(localdb)\MSSQLLocalDB` using Windows Authentication. Open `Database/01_CreateDatabase.sql` and execute it. The script creates `AdoNetDataServiceDb`, the `Products`, `Orders`, and `OrderItems` tables, and eight sample products.

The default connection string in `appsettings.json` is configured for this LocalDB instance:

```text
Server=(localdb)\MSSQLLocalDB;Database=AdoNetDataServiceDb;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=True;MultipleActiveResultSets=False
```

### 3. Restore, build, and run

Open a terminal in the project directory:

```powershell
dotnet restore
dotnet build
dotnet run
```

The included launch profile listens on `http://localhost:5080`. Open Swagger at:

```text
http://localhost:5080/swagger
```

Keep the terminal running while using Swagger.

## API endpoints

| Method | Endpoint | Purpose |
|---|---|---|
| GET | `/api/Products` | Connected `SqlDataReader` retrieval; response cached |
| GET | `/api/Products/disconnected` | Disconnected `SqlDataAdapter` + `DataSet` retrieval |
| GET | `/api/Products/{id}` | Retrieve one product |
| POST | `/api/Products` | Create a product |
| PUT | `/api/Products/{id}` | Update a product |
| DELETE | `/api/Products/{id}` | Delete a product |
| POST | `/api/Orders` | Create an order and update stock in one transaction |
| GET | `/api/Orders/{id}` | Retrieve an order and its lines |

### Example product request

```json
{
  "name": "Portable SSD 2TB",
  "category": "Storage",
  "price": 8999.00,
  "stock": 8
}
```

### Example order request

```json
{
  "customerName": "Sample Customer",
  "items": [
    { "productId": 1, "quantity": 2 },
    { "productId": 2, "quantity": 1 }
  ]
}
```

`AdoNetDataService.http` contains sample requests for a compatible REST client.

## Connected and disconnected access

- The connected product queries use `SqlConnection`, `SqlCommand`, and `SqlDataReader`.
- The disconnected product-list method uses `SqlDataAdapter.Fill()` to populate a `DataSet`, then maps the `Products` data table into response objects.

## Caching

`GET /api/Products` caches the product list with `IMemoryCache`. The duration is set in `appsettings.json` under `CacheSettings:ProductListExpirationSeconds` (default: 120 seconds). The response header is `X-Cache: MISS` when the repository is queried and `X-Cache: HIT` when the cached list is returned. Product create, update, and delete operations invalidate the cached list.

## Transaction handling

`POST /api/Orders` inserts the order header, inserts each order line, decreases product stock, and updates the order total inside one SQL transaction. Product rows are read with update locks and stock changes are guarded by an available-stock condition. The transaction commits only when every operation succeeds. An exception triggers rollback.

The verified rollback test attempted to order one USB-C Hub and 9,999 Wireless Mice. The API returned `400 Bad Request` because only 38 Wireless Mice were available. Follow-up SQL checks showed the USB-C Hub stock remained 18, the Wireless Mouse stock remained 38, and no `Rollback Test` order or order items were persisted.

## Assignment requirement mapping

| Assignment requirement | Implementation |
|---|---|
| Repository class with CRUD using `SqlConnection` and `SqlCommand` | `Data/ProductRepository.cs` |
| Parameterized SQL queries | Parameterized commands in both repositories |
| Disconnected `SqlDataAdapter` and `DataSet` | `GetProductsDisconnected()` and `/api/Products/disconnected` |
| Transaction across multiple tables | `Data/OrderRepository.cs`, `CreateAsync()` |
| At least three JSON REST endpoints | `ProductsController` and `OrdersController` |
| Configurable memory cache | `IMemoryCache`, `Options/CacheSettings.cs`, `appsettings.json` |

## Validation checklist

- [x] Database script executed and sample products loaded.
- [x] `dotnet restore` completed.
- [x] `dotnet build` succeeded with 0 warnings and 0 errors.
- [x] Swagger UI opened.
- [x] Connected product-list endpoint returned JSON (`200 OK`).
- [x] Disconnected product-list endpoint returned JSON (`200 OK`).
- [x] Product-list cache hit observed (`X-Cache: HIT`).
- [x] Product POST, GET, PUT, and DELETE exercised.
- [x] Order creation committed and returned Order ID 1 with a total of ₹3,697.
- [x] Order retrieval returned the saved order and its lines.
- [x] Insufficient-stock order returned a client error.
- [x] SQL checks confirmed rollback left no failed order/items and did not change stock.
- [x] Temporary test product removed; final catalogue retained the eight sample products.

## Evidence screenshots

Selected implementation and testing screenshots are available in [`evidence/`](evidence/). The detailed test procedure and observed results are documented in [`PROJECT_REPORT.md`](PROJECT_REPORT.md).

## Notes

The LocalDB connection string is intended for local development. For deployment, use a managed secret for credentials and a properly validated TLS certificate. `IMemoryCache` is process-local; distributed deployments generally require a distributed cache strategy.
