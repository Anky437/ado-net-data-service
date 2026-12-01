# Project Report

## Develop a Custom ADO.NET Data Service with Caching and Web API Endpoints

**Course:** Advanced Web Programming  
**Application:** AdoNetDataService  
**Platform:** .NET 10 / ASP.NET Core Web API  
**Database:** Microsoft SQL Server LocalDB  
**Implementation date:** 1 December 2026

---

## 1. Abstract

This project implements a reusable data access layer using ADO.NET and exposes its operations through an ASP.NET Core Web API. SQL Server is used for persistent storage. The application demonstrates parameterized CRUD operations, connected and disconnected data retrieval, transaction management across multiple tables, and configurable in-memory caching. Swagger UI is used to exercise the API and inspect JSON responses.

## 2. Objectives

- Create repository classes that use `SqlConnection` and `SqlCommand` for database operations.
- Use parameterized SQL commands for product CRUD operations.
- Demonstrate connected retrieval using `SqlDataReader`.
- Demonstrate disconnected retrieval using `SqlDataAdapter` and `DataSet`.
- Use a SQL transaction to ensure that order creation and inventory updates are atomic.
- Expose REST endpoints that return JSON responses.
- Cache frequently requested product data using `IMemoryCache` with configurable expiration.

## 3. Technologies and environment

| Component | Used in this project |
|---|---|
| Language | C# |
| Runtime / SDK | .NET 10; SDK 10.0.401 |
| Web framework | ASP.NET Core Web API |
| Data access | ADO.NET with `Microsoft.Data.SqlClient` 8.0.0 |
| Database | SQL Server LocalDB (`MSSQLLocalDB`) |
| API documentation and testing | Swagger / OpenAPI |
| Caching | `IMemoryCache` |
| Development environment | Visual Studio Code |

## 4. System architecture

The application is organised into controllers, repositories, models, configuration options, and a SQL Server database.

1. **API controllers** receive HTTP requests, validate request models, call repository methods, and return HTTP status codes with JSON data where appropriate.
2. **Repository classes** contain the ADO.NET commands and mapping logic. They use parameterized SQL rather than concatenating request values into SQL statements.
3. **SqlConnectionFactory** creates SQL connections using the `DefaultConnection` connection string in `appsettings.json`.
4. **SQL Server** stores products, orders, and order items.
5. **IMemoryCache** stores the connected product-list result for a configurable period. Product create, update, and delete operations invalidate the cached list.

## 5. Database design

The database is named `AdoNetDataServiceDb` and contains three related tables:

| Table | Main columns | Purpose |
|---|---|---|
| `Products` | ProductId, Name, Category, Price, Stock, CreatedAt | Product catalogue and inventory |
| `Orders` | OrderId, CustomerName, OrderDate, TotalAmount | Order header information |
| `OrderItems` | OrderItemId, OrderId, ProductId, Quantity, UnitPrice | Products and quantities belonging to an order |

`OrderItems.OrderId` references `Orders.OrderId`, and `OrderItems.ProductId` references `Products.ProductId`. Check constraints prevent non-positive product prices, negative stock, non-positive quantities, and non-positive order-line prices.

The database creation script seeds eight sample products. After API testing and removal of temporary test products, the final catalogue contains the original eight products. The successful test order reduced Wireless Mouse stock from 40 to 38 and Mechanical Keyboard stock from 25 to 24. USB-C Hub stock remained 18 after the failed transaction was rolled back.

## 6. Connected and disconnected ADO.NET access

### 6.1 Connected model

`ProductRepository.GetAllConnectedAsync()` opens a `SqlConnection`, executes a `SqlCommand`, and reads rows using `SqlDataReader`. The connection remains open while the reader is consumed. The single-product lookup uses a parameter named `@ProductId`.

### 6.2 Disconnected model

`ProductRepository.GetProductsDisconnected()` creates a `SqlDataAdapter`, fills a `DataSet` named `ProductData`, and stores the result in a table named `Products`. Once the data is loaded into memory, the result can be shaped into product objects and returned by the API without keeping the database connection open during response processing.

## 7. CRUD operations and parameterized queries

`ProductRepository` implements create, read, update, and delete operations. Input values are passed through typed parameters such as `@Name`, `@Category`, `@Price`, `@Stock`, and `@ProductId`. The product create operation returns the generated identity value. Updates and deletes use the affected-row count to determine whether the requested product existed.

Parameterized commands help prevent SQL injection by keeping user-supplied values separate from SQL command text. Request models also apply data-annotation validation for names, categories, prices, and stock values.

## 8. Transaction management

Order creation is implemented in `OrderRepository.CreateAsync()` using one SQL transaction. Within that transaction, the repository:

1. Inserts a row into `Orders`.
2. Reads each product's name, price, and stock using parameterized commands and update locks.
3. Checks that sufficient stock is available.
4. Decreases the product stock.
5. Inserts the corresponding `OrderItems` row.
6. Updates the order's total amount.
7. Commits only after all requested items have been processed successfully.

If an item is invalid or stock is insufficient, the exception handler rolls back the transaction. This prevents a partially created order, partial order items, or a partial inventory deduction from remaining in the database.

## 9. Web API endpoints

| Method | Endpoint | Function |
|---|---|---|
| GET | `/api/Products` | Connected product retrieval with cache |
| GET | `/api/Products/disconnected` | Disconnected retrieval using `SqlDataAdapter` and `DataSet` |
| GET | `/api/Products/{id}` | Retrieve one product |
| POST | `/api/Products` | Create a product |
| PUT | `/api/Products/{id}` | Update a product |
| DELETE | `/api/Products/{id}` | Delete a product when it is not referenced by an order |
| POST | `/api/Orders` | Create an order and update stock in one transaction |
| GET | `/api/Orders/{id}` | Retrieve an order and its order lines |

The controllers return JSON responses and appropriate HTTP status codes, including `200 OK`, `201 Created`, `204 No Content`, `400 Bad Request`, `404 Not Found`, and `409 Conflict` where applicable.

## 10. Caching strategy

The connected product-list endpoint uses ASP.NET Core `IMemoryCache`. Its absolute expiration is configured by `CacheSettings:ProductListExpirationSeconds` in `appsettings.json`; the configured default is 120 seconds. The endpoint adds an `X-Cache` response header: `MISS` when the repository is queried and the result is placed into the cache, and `HIT` when the cached product list is returned. Product create, update, and delete operations invalidate the product-list cache to avoid returning stale catalogue data.

## 11. Testing procedure and observed results

The project was restored, built, launched, and tested locally using SQL Server LocalDB and Swagger UI.

### 11.1 Environment and build

| Test | Observed result |
|---|---|
| .NET SDK | 10.0.401 detected |
| LocalDB | `MSSQLLocalDB` running |
| Database script | Executed; eight seed products returned |
| `dotnet restore` | Completed successfully |
| `dotnet build` | Build succeeded with 0 warnings and 0 errors |
| API launch | Listening at `http://localhost:5080` |

### 11.2 Endpoint and feature tests

| Test | Observed result | Status |
|---|---|---|
| Connected product-list endpoint | `GET /api/Products` returned `200 OK` with product JSON | Passed |
| Disconnected product-list endpoint | `GET /api/Products/disconnected` returned `200 OK` with product JSON | Passed |
| Memory cache | Product-list response showed `X-Cache: HIT` | Passed |
| Product create | `POST /api/Products` returned `201 Created` | Passed |
| Product read | `GET /api/Products/{id}` returned `200 OK` for an existing test product | Passed |
| Product update | `PUT /api/Products/{id}` returned `204 No Content` | Passed |
| Product delete | `DELETE /api/Products/12` returned `204 No Content`; follow-up GET returned `404 Not Found` | Passed |
| Successful order | `POST /api/Orders` returned `201 Created`; OrderId 1, customer Ankit, total ₹3,697 | Passed |
| Order retrieval | `GET /api/Orders/1` returned `200 OK` with two order lines | Passed |
| Insufficient-stock order | `POST /api/Orders` returned `400 Bad Request` with the message that Wireless Mouse had 38 units available | Passed |
| Rollback verification | Failed order count = 0; failed order-item count = 0; product 1 stock = 38; product 3 stock = 18 | Passed |
| Test-data cleanup | The remaining temporary Testing-category product was removed; final product listing showed the original sample catalogue | Passed |

### 11.3 Successful order calculation

The successful order contained two Wireless Mouse units at ₹599 each and one Mechanical Keyboard at ₹2,499:

`(2 × 599) + (1 × 2499) = ₹3,697`

The API response reported the same total amount. The order was subsequently retrieved successfully using Order ID 1.

### 11.4 Rollback verification

The rollback test attempted to order one USB-C Hub and 9,999 Wireless Mice. The API returned `400 Bad Request` with an insufficient-stock message indicating that 38 Wireless Mouse units were available. SQL verification showed:

- Wireless Mouse stock remained 38.
- USB-C Hub stock remained 18, even though it appeared first in the failed request.
- No order with customer name `Rollback Test` was saved.
- No order items for that failed order were saved.

These observations demonstrate that the transaction did not leave partial order or inventory changes.

## 12. Conclusion

The project demonstrates connected and disconnected ADO.NET access in one repository-based ASP.NET Core Web API. Parameterized SQL commands are used for database input, `SqlDataAdapter` and `DataSet` provide disconnected retrieval, and `IMemoryCache` reduces repeated product-list reads. Multi-table order processing uses a SQL transaction so that successful operations commit together and failed operations roll back. The local build and API tests confirmed the required data-access, API, caching, CRUD, and transaction behaviours.

## 13. Evidence

The `evidence/` directory contains screenshots captured during implementation and testing, including the successful build, API responses, cache hit, successful order, rollback error, SQL rollback verification, and final data cleanup.
