using System.Data;
using AdoNetDataService.Data;
using AdoNetDataService.Models;
using AdoNetDataService.Options;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace AdoNetDataService.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ProductsController : ControllerBase
{
    private const string ProductListCacheKey = "products:all";

    private readonly ProductRepository _repository;
    private readonly IMemoryCache _memoryCache;
    private readonly CacheSettings _cacheSettings;
    private readonly ILogger<ProductsController> _logger;

    public ProductsController(
        ProductRepository repository,
        IMemoryCache memoryCache,
        IOptions<CacheSettings> cacheOptions,
        ILogger<ProductsController> logger)
    {
        _repository = repository;
        _memoryCache = memoryCache;
        _cacheSettings = cacheOptions.Value;
        _logger = logger;
    }

    /// <summary>Connected retrieval using SqlDataReader, with an in-memory cache.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(List<Product>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<Product>>> GetAll(
        CancellationToken cancellationToken)
    {
        if (_memoryCache.TryGetValue(ProductListCacheKey, out List<Product>? cachedProducts)
            && cachedProducts is not null)
        {
            Response.Headers["X-Cache"] = "HIT";
            return Ok(cachedProducts);
        }

        var products = await _repository.GetAllConnectedAsync(cancellationToken);
        var expirationSeconds = Math.Clamp(
            _cacheSettings.ProductListExpirationSeconds, 1, 86400);

        _memoryCache.Set(
            ProductListCacheKey,
            products,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(expirationSeconds)
            });

        Response.Headers["X-Cache"] = "MISS";
        return Ok(products);
    }

    /// <summary>Disconnected retrieval using SqlDataAdapter and DataSet.</summary>
    [HttpGet("disconnected")]
    [ProducesResponseType(typeof(List<Product>), StatusCodes.Status200OK)]
    public ActionResult<List<Product>> GetDisconnected()
    {
        using DataSet dataSet = _repository.GetProductsDisconnected();
        var table = dataSet.Tables["Products"];
        var products = new List<Product>();

        if (table is not null)
        {
            foreach (DataRow row in table.Rows)
            {
                products.Add(new Product
                {
                    ProductId = Convert.ToInt32(row["ProductId"]),
                    Name = Convert.ToString(row["Name"]) ?? string.Empty,
                    Category = Convert.ToString(row["Category"]) ?? string.Empty,
                    Price = Convert.ToDecimal(row["Price"]),
                    Stock = Convert.ToInt32(row["Stock"]),
                    CreatedAt = Convert.ToDateTime(row["CreatedAt"])
                });
            }
        }

        return Ok(products);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(Product), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Product>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var product = await _repository.GetByIdAsync(id, cancellationToken);
        return product is null ? NotFound() : Ok(product);
    }

    [HttpPost]
    [ProducesResponseType(typeof(Product), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<Product>> Create(
        [FromBody] ProductWriteRequest request,
        CancellationToken cancellationToken)
    {
        var productId = await _repository.CreateAsync(request, cancellationToken);
        _memoryCache.Remove(ProductListCacheKey);

        var createdProduct = await _repository.GetByIdAsync(productId, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = productId }, createdProduct);
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(
        int id,
        [FromBody] ProductWriteRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _repository.UpdateAsync(id, request, cancellationToken);
        if (!updated)
        {
            return NotFound();
        }

        _memoryCache.Remove(ProductListCacheKey);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        int id,
        CancellationToken cancellationToken)
    {
        try
        {
            var deleted = await _repository.DeleteAsync(id, cancellationToken);
            if (!deleted)
            {
                return NotFound();
            }

            _memoryCache.Remove(ProductListCacheKey);
            return NoContent();
        }
        catch (SqlException exception) when (exception.Number == 547)
        {
            _logger.LogInformation(exception, "Product {ProductId} is referenced by an order.", id);
            return Conflict(new
            {
                message = "This product cannot be deleted because it is referenced by an order."
            });
        }
    }
}
