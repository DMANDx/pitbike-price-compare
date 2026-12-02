namespace PriceListComparer;

internal sealed record CsvRow(int Line, IReadOnlyList<string> Fields);

internal sealed record CatalogItem(
    string Sku,
    decimal UnitPrice,
    int StockUnits,
    IReadOnlyList<int> SourceLines);

internal sealed record PriceItem(
    string Sku,
    string Name,
    decimal UnitPrice,
    int UnitsPerPack,
    int StockUnits,
    IReadOnlyList<int> SourceLines);

internal enum DuplicateKind
{
    Identical,
    Conflict
}

internal sealed record DuplicateInfo(
    string Sku,
    string Dataset,
    DuplicateKind Kind,
    IReadOnlyList<int> Lines,
    string Details);

internal sealed class ReviewItem
{
    public string Sku { get; init; } = "";
    public string? Name { get; set; }
    public decimal? CatalogPrice { get; set; }
    public int? CatalogStock { get; set; }
    public List<string> Reasons { get; } = [];
    public List<string> Details { get; } = [];
    public List<int> CatalogLines { get; } = [];
    public List<int> PriceLines { get; } = [];

    public void AddReason(string reason)
    {
        if (!Reasons.Contains(reason))
            Reasons.Add(reason);
    }

    public void AddDetail(string detail)
    {
        if (!Details.Contains(detail))
            Details.Add(detail);
    }
}

internal sealed class SkuResult
{
    public required string Sku { get; init; }
    public CatalogItem? Catalog { get; init; }
    public PriceItem? Price { get; init; }

    public string Name => Price?.Name ?? "";
    public bool IsNew => Catalog is null && Price is not null;
    public bool IsMissingInPriceList => Catalog is not null && Price is null;

    public bool HasPriceChange =>
        Catalog is not null &&
        Price is not null &&
        Math.Abs(Catalog.UnitPrice - Price.UnitPrice) >= 0.005m;

    public bool HasStockChange =>
        Catalog is not null &&
        Price is not null &&
        Catalog.StockUnits != Price.StockUnits;

    public bool IsUnchanged =>
        Catalog is not null &&
        Price is not null &&
        !HasPriceChange &&
        !HasStockChange;

    public bool IsAvailableForPublication => Price is not null && Price.StockUnits > 0;

    public decimal PriceDelta => (Price?.UnitPrice ?? 0m) - (Catalog?.UnitPrice ?? 0m);
    public int StockDelta => (Price?.StockUnits ?? 0) - (Catalog?.StockUnits ?? 0);

    public IReadOnlyList<int> CatalogLines => Catalog?.SourceLines ?? [];
    public IReadOnlyList<int> PriceLines => Price?.SourceLines ?? [];
}

internal sealed record ComparisonReport
{
    public required IReadOnlyList<SkuResult> Results { get; init; }
    public required IReadOnlyList<ReviewItem> Reviews { get; init; }
    public required IReadOnlyList<DuplicateInfo> Duplicates { get; init; }
    public required int CatalogSkuCount { get; init; }
    public required int PriceSkuCount { get; init; }
    public required string CatalogFile { get; init; }
    public required string PricesFile { get; init; }
    public DateTimeOffset GeneratedAt { get; init; } = DateTimeOffset.Now;
}
