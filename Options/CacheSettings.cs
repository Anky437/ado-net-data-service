namespace AdoNetDataService.Options;

public sealed class CacheSettings
{
    public const string SectionName = "CacheSettings";

    // Product list cache lifetime is configurable in appsettings.json.
    public int ProductListExpirationSeconds { get; set; } = 120;
}
