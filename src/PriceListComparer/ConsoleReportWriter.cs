namespace PriceListComparer;

internal static class ConsoleReportWriter
{
    private sealed record Line(string Sku, string Name, string Details);

    public static void Write(TextWriter writer, ComparisonReport report, string reportPath, string csvPath)
    {
        var newItems = report.Results.Where(r => r.IsNew).ToList();
        var priceChanges = report.Results.Where(r => r.HasPriceChange).ToList();
        var stockChanges = report.Results.Where(r => r.HasStockChange).ToList();
        var unchanged = report.Results.Where(r => r.IsUnchanged).ToList();
        var unavailable = report.Results.Count(r => r.Price is not null && !r.IsAvailableForPublication);
        var identicalDuplicates = report.Duplicates.Count(d => d.Kind == DuplicateKind.Identical);
        var conflictDuplicates = report.Duplicates.Count(d => d.Kind == DuplicateKind.Conflict);

        writer.WriteLine("СРАВНЕНИЕ КАТАЛОГА И ПРАЙСА");
        writer.WriteLine(new string('=', 27));
        writer.WriteLine($"Дата:    {report.GeneratedAt:yyyy-MM-dd HH:mm}");
        writer.WriteLine($"Каталог: {report.CatalogFile}");
        writer.WriteLine($"Прайс:   {report.PricesFile}");
        writer.WriteLine();

        writer.WriteLine("ИТОГИ");
        writer.WriteLine("-----");
        Stat(writer, "Артикулов в каталоге", report.CatalogSkuCount);
        Stat(writer, "Уникальных в прайсе", report.PriceSkuCount);
        Stat(writer, "Новые позиции", newItems.Count);
        Stat(writer, "Изменения цены", priceChanges.Count);
        Stat(writer, "Изменения наличия", stockChanges.Count);
        Stat(writer, "Без изменений", unchanged.Count);
        Stat(writer, "На проверку", report.Reviews.Count);
        Stat(writer, "Недоступны", unavailable);
        Stat(writer, "Дубли", $"{report.Duplicates.Count} (одинаковых: {identicalDuplicates}, конфликтов: {conflictDuplicates})");
        writer.WriteLine();

        WriteItems(writer, "НОВЫЕ ПОЗИЦИИ", newItems
            .Select(item => new Line(
                item.Sku,
                item.Name,
                $"{Values.Money(item.Price!.UnitPrice)} руб./шт, {item.Price.StockUnits} шт." +
                AvailabilityNote(item.Price.StockUnits)))
            .ToList());

        WriteItems(writer, "ИЗМЕНЕНИЯ ЦЕНЫ", priceChanges
            .Select(item => new Line(
                item.Sku,
                item.Name,
                $"{Values.Money(item.Catalog!.UnitPrice)} → {Values.Money(item.Price!.UnitPrice)} руб./шт " +
                $"({Values.SignedMoney(item.PriceDelta)}, {Percent(item.Catalog.UnitPrice, item.Price.UnitPrice)})"))
            .ToList());

        WriteItems(writer, "ИЗМЕНЕНИЯ НАЛИЧИЯ", stockChanges
            .Select(item => new Line(
                item.Sku,
                item.Name,
                $"{item.Catalog!.StockUnits} → {item.Price!.StockUnits} шт. " +
                $"({Values.SignedInt(item.StockDelta)})" +
                AvailabilityNote(item.Price.StockUnits)))
            .ToList());

        WriteItems(writer, "БЕЗ ИЗМЕНЕНИЙ", unchanged
            .Select(item => new Line(
                item.Sku,
                item.Name,
                $"{Values.Money(item.Price!.UnitPrice)} руб./шт, {item.Price.StockUnits} шт." +
                AvailabilityNote(item.Price.StockUnits)))
            .ToList());

        WriteReviews(writer, report.Reviews);

        writer.WriteLine($"Отчёт: {Path.GetFullPath(reportPath)}");
        writer.WriteLine($"CSV:   {Path.GetFullPath(csvPath)}");
    }

    private static void WriteItems(TextWriter writer, string title, IReadOnlyList<Line> items)
    {
        writer.WriteLine(title);
        writer.WriteLine(new string('-', title.Length));

        if (items.Count == 0)
        {
            writer.WriteLine("Нет.");
            writer.WriteLine();
            return;
        }

        var skuWidth = Math.Clamp(items.Max(item => item.Sku.Length), 7, 14);
        var nameWidth = Math.Clamp(items.Max(item => item.Name.Length), 6, 18);

        foreach (var item in items)
        {
            var sku = Fit(item.Sku, skuWidth).PadRight(skuWidth);
            var name = Fit(item.Name, nameWidth).PadRight(nameWidth);
            writer.WriteLine($"{sku}  {name}  {item.Details}");
        }

        writer.WriteLine();
    }

    private static void WriteReviews(TextWriter writer, IReadOnlyList<ReviewItem> reviews)
    {
        const string title = "НА ПРОВЕРКУ";
        writer.WriteLine(title);
        writer.WriteLine(new string('-', title.Length));

        if (reviews.Count == 0)
        {
            writer.WriteLine("Нет.");
            writer.WriteLine();
            return;
        }

        var skuWidth = Math.Clamp(reviews.Max(item => item.Sku.Length), 7, 14);

        foreach (var review in reviews)
        {
            var sku = review.Sku.Length == 0 ? "(пустой)" : review.Sku;
            var reasons = review.Reasons.Count == 0
                ? "требует проверки"
                : string.Join("; ", review.Reasons);
            var lines = LineRefs(review.CatalogLines, review.PriceLines);

            writer.WriteLine(
                $"{Fit(sku, skuWidth).PadRight(skuWidth)}  {reasons}" +
                (lines.Length > 0 ? $" — {lines}" : ""));
        }

        writer.WriteLine();
    }

    private static void Stat(TextWriter writer, string label, int value) =>
        writer.WriteLine($"{(label + ":").PadRight(25)} {value,3}");

    private static void Stat(TextWriter writer, string label, string value) =>
        writer.WriteLine($"{(label + ":").PadRight(25)} {value}");

    private static string Percent(decimal oldPrice, decimal newPrice)
    {
        if (oldPrice == 0m)
            return "—";

        var percent = (newPrice - oldPrice) / oldPrice * 100m;
        return percent.ToString("+0.00;-0.00;0.00", System.Globalization.CultureInfo.InvariantCulture) + "%";
    }

    private static string AvailabilityNote(int stockUnits) =>
        stockUnits > 0 ? "" : " — недоступен";

    private static string LineRefs(IReadOnlyList<int> catalogLines, IReadOnlyList<int> priceLines)
    {
        var parts = new List<string>();
        if (catalogLines.Count > 0)
            parts.Add("каталог: " + string.Join(", ", catalogLines));
        if (priceLines.Count > 0)
            parts.Add("прайс: " + string.Join(", ", priceLines));

        return string.Join("; ", parts);
    }

    private static string Fit(string value, int width)
    {
        if (value.Length <= width)
            return value;

        return width <= 1 ? value[..width] : value[..(width - 1)] + "…";
    }
}
