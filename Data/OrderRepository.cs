using System.Data;
using AdoNetDataService.Models;
using Microsoft.Data.SqlClient;

namespace AdoNetDataService.Data;

/// <summary>
/// Creates an order and its order lines in one SQL transaction. Stock is
/// locked and decremented inside the same transaction so a partial order
/// cannot be committed.
/// </summary>
public sealed class OrderRepository
{
    private readonly SqlConnectionFactory _connectionFactory;

    public OrderRepository(SqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<OrderResponse> CreateAsync(
        CreateOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        using var transaction = connection.BeginTransaction(IsolationLevel.ReadCommitted);

        try
        {
            const string insertOrderSql = """
                INSERT INTO dbo.Orders (CustomerName, TotalAmount)
                OUTPUT INSERTED.OrderId
                VALUES (@CustomerName, 0);
                """;

            int orderId;
            await using (var orderCommand = new SqlCommand(
                insertOrderSql, connection, transaction))
            {
                orderCommand.Parameters.Add("@CustomerName", SqlDbType.NVarChar, 100)
                    .Value = request.CustomerName.Trim();
                orderId = Convert.ToInt32(
                    await orderCommand.ExecuteScalarAsync(cancellationToken));
            }

            var response = new OrderResponse
            {
                OrderId = orderId,
                CustomerName = request.CustomerName.Trim(),
                OrderDate = DateTime.UtcNow
            };

            decimal totalAmount = 0m;

            foreach (var item in request.Items)
            {
                string productName;
                decimal unitPrice;
                int availableStock;

                // UPDLOCK keeps the selected product row locked until commit/rollback.
                const string productSql = """
                    SELECT Name, Price, Stock
                    FROM dbo.Products WITH (UPDLOCK, ROWLOCK)
                    WHERE ProductId = @ProductId;
                    """;

                await using (var productCommand = new SqlCommand(
                    productSql, connection, transaction))
                {
                    productCommand.Parameters.Add("@ProductId", SqlDbType.Int).Value = item.ProductId;
                    await using var reader = await productCommand.ExecuteReaderAsync(cancellationToken);

                    if (!await reader.ReadAsync(cancellationToken))
                    {
                        throw new InvalidOperationException(
                            $"Product {item.ProductId} does not exist.");
                    }

                    productName = reader.GetString(reader.GetOrdinal("Name"));
                    unitPrice = reader.GetDecimal(reader.GetOrdinal("Price"));
                    availableStock = reader.GetInt32(reader.GetOrdinal("Stock"));
                }

                if (availableStock < item.Quantity)
                {
                    throw new InvalidOperationException(
                        $"Insufficient stock for '{productName}'. Available: {availableStock}.");
                }

                const string updateStockSql = """
                    UPDATE dbo.Products
                    SET Stock = Stock - @Quantity
                    WHERE ProductId = @ProductId AND Stock >= @Quantity;
                    """;

                await using (var stockCommand = new SqlCommand(
                    updateStockSql, connection, transaction))
                {
                    stockCommand.Parameters.Add("@Quantity", SqlDbType.Int).Value = item.Quantity;
                    stockCommand.Parameters.Add("@ProductId", SqlDbType.Int).Value = item.ProductId;
                    var rowsUpdated = await stockCommand.ExecuteNonQueryAsync(cancellationToken);
                    if (rowsUpdated != 1)
                    {
                        throw new InvalidOperationException(
                            $"Stock could not be reserved for '{productName}'. Please retry.");
                    }
                }

                const string insertLineSql = """
                    INSERT INTO dbo.OrderItems (OrderId, ProductId, Quantity, UnitPrice)
                    VALUES (@OrderId, @ProductId, @Quantity, @UnitPrice);
                    """;

                await using (var lineCommand = new SqlCommand(
                    insertLineSql, connection, transaction))
                {
                    lineCommand.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;
                    lineCommand.Parameters.Add("@ProductId", SqlDbType.Int).Value = item.ProductId;
                    lineCommand.Parameters.Add("@Quantity", SqlDbType.Int).Value = item.Quantity;

                    var unitPriceParameter = lineCommand.Parameters.Add("@UnitPrice", SqlDbType.Decimal);
                    unitPriceParameter.Precision = 10;
                    unitPriceParameter.Scale = 2;
                    unitPriceParameter.Value = unitPrice;

                    await lineCommand.ExecuteNonQueryAsync(cancellationToken);
                }

                response.Items.Add(new OrderLineResponse
                {
                    ProductId = item.ProductId,
                    ProductName = productName,
                    Quantity = item.Quantity,
                    UnitPrice = unitPrice
                });
                totalAmount += unitPrice * item.Quantity;
            }

            const string updateTotalSql =
                "UPDATE dbo.Orders SET TotalAmount = @TotalAmount WHERE OrderId = @OrderId;";

            await using (var totalCommand = new SqlCommand(
                updateTotalSql, connection, transaction))
            {
                var totalParameter = totalCommand.Parameters.Add("@TotalAmount", SqlDbType.Decimal);
                totalParameter.Precision = 12;
                totalParameter.Scale = 2;
                totalParameter.Value = totalAmount;
                totalCommand.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;
                await totalCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            response.TotalAmount = totalAmount;
            await transaction.CommitAsync(cancellationToken);
            return response;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public async Task<OrderResponse?> GetByIdAsync(
        int orderId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT o.OrderId, o.CustomerName, o.OrderDate, o.TotalAmount,
                   oi.ProductId, p.Name AS ProductName, oi.Quantity, oi.UnitPrice
            FROM dbo.Orders AS o
            INNER JOIN dbo.OrderItems AS oi ON oi.OrderId = o.OrderId
            INNER JOIN dbo.Products AS p ON p.ProductId = oi.ProductId
            WHERE o.OrderId = @OrderId
            ORDER BY oi.OrderItemId;
            """;

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@OrderId", SqlDbType.Int).Value = orderId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        OrderResponse? response = null;
        while (await reader.ReadAsync(cancellationToken))
        {
            response ??= new OrderResponse
            {
                OrderId = reader.GetInt32(reader.GetOrdinal("OrderId")),
                CustomerName = reader.GetString(reader.GetOrdinal("CustomerName")),
                OrderDate = reader.GetDateTime(reader.GetOrdinal("OrderDate")),
                TotalAmount = reader.GetDecimal(reader.GetOrdinal("TotalAmount"))
            };

            response.Items.Add(new OrderLineResponse
            {
                ProductId = reader.GetInt32(reader.GetOrdinal("ProductId")),
                ProductName = reader.GetString(reader.GetOrdinal("ProductName")),
                Quantity = reader.GetInt32(reader.GetOrdinal("Quantity")),
                UnitPrice = reader.GetDecimal(reader.GetOrdinal("UnitPrice"))
            });
        }

        return response;
    }
}
