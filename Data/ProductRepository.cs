using System.Data;
using AdoNetDataService.Models;
using Microsoft.Data.SqlClient;

namespace AdoNetDataService.Data;

/// <summary>
/// Product data access using the connected SqlDataReader model and the
/// disconnected SqlDataAdapter/DataSet model.
/// </summary>
public sealed class ProductRepository
{
    private const string SelectColumns =
        "ProductId, Name, Category, Price, Stock, CreatedAt";

    private readonly SqlConnectionFactory _connectionFactory;

    public ProductRepository(SqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    // Connected model: keeps a connection open while SqlDataReader streams rows.
    public async Task<List<Product>> GetAllConnectedAsync(
        CancellationToken cancellationToken = default)
    {
        var products = new List<Product>();
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            $"SELECT {SelectColumns} FROM dbo.Products ORDER BY ProductId;",
            connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            products.Add(MapProduct(reader));
        }

        return products;
    }

    public async Task<Product?> GetByIdAsync(
        int productId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = new SqlCommand(
            $"SELECT {SelectColumns} FROM dbo.Products WHERE ProductId = @ProductId;",
            connection);
        command.Parameters.Add("@ProductId", SqlDbType.Int).Value = productId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? MapProduct(reader) : null;
    }

    // Disconnected model: SqlDataAdapter fills a DataSet, then the connection can close.
    public DataSet GetProductsDisconnected()
    {
        using var connection = _connectionFactory.CreateConnection();
        using var adapter = new SqlDataAdapter(
            $"SELECT {SelectColumns} FROM dbo.Products ORDER BY ProductId;",
            connection);

        var dataSet = new DataSet("ProductData");
        adapter.Fill(dataSet, "Products");
        return dataSet;
    }

    public async Task<int> CreateAsync(
        ProductWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO dbo.Products (Name, Category, Price, Stock)
            OUTPUT INSERTED.ProductId
            VALUES (@Name, @Category, @Price, @Stock);
            """;

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddProductParameters(command, request);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result);
    }

    public async Task<bool> UpdateAsync(
        int productId,
        ProductWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.Products
            SET Name = @Name,
                Category = @Category,
                Price = @Price,
                Stock = @Stock
            WHERE ProductId = @ProductId;
            """;

        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(sql, connection);
        AddProductParameters(command, request);
        command.Parameters.Add("@ProductId", SqlDbType.Int).Value = productId;

        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    public async Task<bool> DeleteAsync(
        int productId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = _connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = new SqlCommand(
            "DELETE FROM dbo.Products WHERE ProductId = @ProductId;",
            connection);
        command.Parameters.Add("@ProductId", SqlDbType.Int).Value = productId;

        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    private static void AddProductParameters(
        SqlCommand command,
        ProductWriteRequest request)
    {
        command.Parameters.Add("@Name", SqlDbType.NVarChar, 100).Value = request.Name.Trim();
        command.Parameters.Add("@Category", SqlDbType.NVarChar, 60).Value = request.Category.Trim();

        var priceParameter = command.Parameters.Add("@Price", SqlDbType.Decimal);
        priceParameter.Precision = 10;
        priceParameter.Scale = 2;
        priceParameter.Value = request.Price;

        command.Parameters.Add("@Stock", SqlDbType.Int).Value = request.Stock;
    }

    private static Product MapProduct(SqlDataReader reader) => new()
    {
        ProductId = reader.GetInt32(reader.GetOrdinal("ProductId")),
        Name = reader.GetString(reader.GetOrdinal("Name")),
        Category = reader.GetString(reader.GetOrdinal("Category")),
        Price = reader.GetDecimal(reader.GetOrdinal("Price")),
        Stock = reader.GetInt32(reader.GetOrdinal("Stock")),
        CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
    };
}
