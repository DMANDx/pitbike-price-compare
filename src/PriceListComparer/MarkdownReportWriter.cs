using System.Globalization;
using System.Text;

namespace PriceListComparer;

internal static class MarkdownReportWriter
{
    public static string Write(ComparisonReport report)
    {
        var sb = new StringBuilder();
        var newItems = report.Results.Where(r => r.IsNew).ToList();
        var priceChanges = report.Results.Where(r => r.HasPriceChange).ToList();
        var stockChanges = report.Results.Where(r => r.HasStockChange).ToList();
        var unchanged = report.Results.Where(r => r.IsUnchanged).ToList();
        var missing = report.Results.Where(r => r.IsMissingInPriceList).ToList();
        var unavailable = report.Results.Count(r => r.Price is not null && !r.IsAvailableForPublication);

        sb.AppendLine("# Сравнение каталога и прайса поставщика");
        sb.AppendLine();
        sb.AppendLine($"**Дата формирования:** {report.GeneratedAt.ToString("yyyy-MM-dd HH:mm zzz", CultureInfo.InvariantCulture)}");
        sb.AppendLine();
        sb.AppendLine($"**Текущий каталог:** `{report.CatalogFile}`");
        sb.AppendLine();
        sb.AppendLine($"**Прайс поставщика:** `{report.PricesFile}`");
        sb.AppendLine();
        sb.AppendLine("Артикулы приведены к верхнему регистру и очищены от пробелов по краям. " +
                      "Цены пересчитаны в рубли за штуку, остатки — в штуки. " +
                      "Позиции с нулевым остатком помечены как недоступные для публикации.");
        sb.AppendLine();

        sb.AppendLine("## Сводка");
        sb.AppendLine();
        sb.AppendLine("| Показатель | Значение |");
        sb.AppendLine("|---|---:|");
        sb.AppendLine($"| Артикулов в текущем каталоге | {report.CatalogSkuCount} |");
        sb.AppendLine($"| Уникальных артикулов в прайсе | {report.PriceSkuCount} |");
        sb.AppendLine($"| Новые позиции | {newItems.Count} |");
        sb.AppendLine($"| Изменения цены | {priceChanges.Count} |");
        sb.AppendLine($"| Изменения наличия | {stockChanges.Count} |");
        sb.AppendLine($"| Без изменений | {unchanged.Count} |");
        sb.AppendLine($"| Требуют проверки | {report.Reviews.Count} |");
        sb.AppendLine($"| Недоступны для публикации | {unavailable} |");
        sb.AppendLine();
        sb.AppendLine("Позиции, у которых изменились и цена, и наличие, учитываются в обеих строках — " +
                      "«Изменения цены» и «Изменения наличия».");
        sb.AppendLine();

        AppendNewItems(sb, newItems);
        AppendPriceChanges(sb, priceChanges);
        AppendStockChanges(sb, stockChanges);
        AppendUnchanged(sb, unchanged);
        AppendMissing(sb, missing);
        AppendReviews(sb, report.Reviews);
        AppendDuplicates(sb, report.Duplicates);

        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("Отчёт сформирован автоматически. Данные не загружались на сайт или Авито.");
        sb.AppendLine();

        return sb.ToString();
    }

    private static void AppendNewItems(StringBuilder sb, IReadOnlyList<SkuResult> items)
    {
        sb.AppendLine($"## Новые позиции ({items.Count})");
        sb.AppendLine();
        sb.AppendLine("Есть в прайсе, но отсутствуют в текущем каталоге.");
        sb.AppendLine();

        if (items.Count == 0)
        {
            sb.AppendLine("Нет.");
            sb.AppendLine();
            return;
        }

        sb.AppendLine("| Артикул | Название | Цена, ₽/шт | Остаток, шт | Публикация | Строки прайса |");
        sb.AppendLine("|---|---|---:|---:|---|---|");
        foreach (var item in items)
        {
            sb.AppendLine(
                $"| {E(item.Sku)} | {E(item.Name)} | {Values.Money(item.Price!.UnitPrice)} | " +
                $"{item.Price.StockUnits} | {Availability(item)} | {Lines([], item.PriceLines)} |");
        }
        sb.AppendLine();
    }

    private static void AppendPriceChanges(StringBuilder sb, IReadOnlyList<SkuResult> items)
    {
        sb.AppendLine($"## Изменения цены ({items.Count})");
        sb.AppendLine();
        sb.AppendLine("Сравнение цены за штуку: цена прайса пересчитана как «цена упаковки / штук в упаковке».");
        sb.AppendLine();

        if (items.Count == 0)
        {
            sb.AppendLine("Нет.");
            sb.AppendLine();
            return;
        }

        sb.AppendLine("| Артикул | Название | Было, ₽/шт | Стало, ₽/шт | Δ, ₽ | Δ, % | Публикация | Строки |");
        sb.AppendLine("|---|---|---:|---:|---:|---:|---|---|");
        foreach (var item in items)
        {
            sb.AppendLine(
                $"| {E(item.Sku)} | {E(item.Name)} | {Values.Money(item.Catalog!.UnitPrice)} | " +
                $"{Values.Money(item.Price!.UnitPrice)} | {Values.SignedMoney(item.PriceDelta)} | " +
                $"{Percent(item.Catalog.UnitPrice, item.Price.UnitPrice)} | {Availability(item)} | " +
                $"{Lines(item.CatalogLines, item.PriceLines)} |");
        }
        sb.AppendLine();
    }

    private static void AppendStockChanges(StringBuilder sb, IReadOnlyList<SkuResult> items)
    {
        sb.AppendLine($"## Изменения наличия ({items.Count})");
        sb.AppendLine();
        sb.AppendLine("Остаток прайса пересчитан как «остаток упаковок × штук в упаковке».");
        sb.AppendLine();

        if (items.Count == 0)
        {
            sb.AppendLine("Нет.");
            sb.AppendLine();
            return;
        }

        sb.AppendLine("| Артикул | Название | Было, шт | Стало, шт | Δ, шт | Публикация | Строки |");
        sb.AppendLine("|---|---|---:|---:|---:|---|---|");
        foreach (var item in items)
        {
            sb.AppendLine(
                $"| {E(item.Sku)} | {E(item.Name)} | {item.Catalog!.StockUnits} | " +
                $"{item.Price!.StockUnits} | {Values.SignedInt(item.StockDelta)} | " +
                $"{Availability(item)} | {Lines(item.CatalogLines, item.PriceLines)} |");
        }
        sb.AppendLine();
    }

    private static void AppendUnchanged(StringBuilder sb, IReadOnlyList<SkuResult> items)
    {
        sb.AppendLine($"## Без изменений ({items.Count})");
        sb.AppendLine();
        sb.AppendLine("Цена за штуку и остаток в штуках совпадают.");
        sb.AppendLine();

        if (items.Count == 0)
        {
            sb.AppendLine("Нет.");
            sb.AppendLine();
            return;
        }

        sb.AppendLine("| Артикул | Название | Цена, ₽/шт | Остаток, шт | Публикация | Строки |");
        sb.AppendLine("|---|---|---:|---:|---|---|");
        foreach (var item in items)
        {
            sb.AppendLine(
                $"| {E(item.Sku)} | {E(item.Name)} | {Values.Money(item.Price!.UnitPrice)} | " +
                $"{item.Price.StockUnits} | {Availability(item)} | " +
                $"{Lines(item.CatalogLines, item.PriceLines)} |");
        }
        sb.AppendLine();
    }

    private static void AppendMissing(StringBuilder sb, IReadOnlyList<SkuResult> items)
    {
        if (items.Count == 0)
            return;

        sb.AppendLine($"## Нет в прайсе ({items.Count})");
        sb.AppendLine();
        sb.AppendLine("Позиции каталога, для которых не нашлось корректной строки в прайсе.");
        sb.AppendLine();
        sb.AppendLine("| Артикул | Цена, ₽/шт | Остаток, шт | Строки каталога | Комментарий |");
        sb.AppendLine("|---|---:|---:|---|---|");
        foreach (var item in items)
        {
            sb.AppendLine(
                $"| {E(item.Sku)} | {Values.Money(item.Catalog!.UnitPrice)} | {item.Catalog.StockUnits} | " +
                $"{LinesOnly(item.CatalogLines)} | Оставлено в каталоге без изменений |");
        }
        sb.AppendLine();
    }

    private static void AppendReviews(StringBuilder sb, IReadOnlyList<ReviewItem> reviews)
    {
        sb.AppendLine($"## Ошибки и позиции на проверку ({reviews.Count})");
        sb.AppendLine();
        sb.AppendLine("Эти артикулы исключены из автоматического сравнения до устранения замечаний. " +
                      "Исходные строки указаны для проверки вручную.");
        sb.AppendLine();

        if (reviews.Count == 0)
        {
            sb.AppendLine("Нет.");
            sb.AppendLine();
            return;
        }

        sb.AppendLine("| Артикул | Проблемы | Каталог, строки | Прайс, строки | Детали |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var review in reviews)
        {
            var sku = review.Sku.Length == 0 ? "(пустой артикул)" : E(review.Sku);
            var problems = review.Reasons.Count == 0 ? "—" : E(string.Join("; ", review.Reasons));
            var details = review.Details.Count == 0
                ? "—"
                : string.Join("<br>", review.Details.Select(E));

            sb.AppendLine(
                $"| {sku} | {problems} | {LinesOnly(review.CatalogLines)} | " +
                $"{LinesOnly(review.PriceLines)} | {details} |");
        }
        sb.AppendLine();
    }

    private static void AppendDuplicates(StringBuilder sb, IReadOnlyList<DuplicateInfo> duplicates)
    {
        sb.AppendLine($"## Дубли ({duplicates.Count})");
        sb.AppendLine();

        if (duplicates.Count == 0)
        {
            sb.AppendLine("Нет.");
            sb.AppendLine();
            return;
        }

        sb.AppendLine("| Артикул | Набор | Тип | Строки | Комментарий |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var duplicate in duplicates)
        {
            var type = duplicate.Kind == DuplicateKind.Identical ? "Одинаковый дубль" : "Конфликт";
            var action = duplicate.Kind == DuplicateKind.Identical
                ? "Учтён один раз."
                : "Отправлен на проверку.";

            sb.AppendLine(
                $"| {E(duplicate.Sku)} | {duplicate.Dataset} | {type} | " +
                $"{LinesOnly(duplicate.Lines)} | {E(duplicate.Details)} {action} |");
        }
        sb.AppendLine();
    }

    private static string Availability(SkuResult item) =>
        item.Price is null
            ? "—"
            : item.IsAvailableForPublication ? "доступен" : "**недоступен**";

    private static string Percent(decimal oldPrice, decimal newPrice)
    {
        if (oldPrice == 0m)
            return "—";

        var percent = (newPrice - oldPrice) / oldPrice * 100m;
        return percent.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture) + "%";
    }

    private static string Lines(IReadOnlyList<int> catalogLines, IReadOnlyList<int> priceLines)
    {
        var parts = new List<string>();
        if (catalogLines.Count > 0)
            parts.Add("каталог: " + LinesOnly(catalogLines));
        if (priceLines.Count > 0)
            parts.Add("прайс: " + LinesOnly(priceLines));

        return parts.Count == 0 ? "—" : string.Join("; ", parts);
    }

    private static string LinesOnly(IReadOnlyList<int> lines) =>
        lines.Count == 0 ? "—" : string.Join(", ", lines);

    private static string E(string? value) =>
        (value ?? "")
        .Replace("|", "\\|", StringComparison.Ordinal)
        .Replace("\r", " ", StringComparison.Ordinal)
        .Replace("\n", " ", StringComparison.Ordinal);
}
