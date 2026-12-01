using System.ComponentModel.DataAnnotations;

namespace AdoNetDataService.Models;

public sealed class ProductWriteRequest
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(60, MinimumLength = 2)]
    public string Category { get; set; } = string.Empty;

    [Range(typeof(decimal), "0.01", "99999999.99")]
    public decimal Price { get; set; }

    [Range(0, 1000000)]
    public int Stock { get; set; }
}
