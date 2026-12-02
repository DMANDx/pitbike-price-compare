using System.Text;

namespace PriceListComparer;

internal static class CsvReportWriter
{
    public static string Write(ComparisonReport report)
    {
        var sb = new StringBuilder();
        AppendRow(
            sb,
            "Категория",
            "Артикул",
            "Название",
            "ЦенаКаталог",
            "ЦенаПрайс",
            "ДельтаЦены",
            "ОстатокКаталог",
            "ОстатокПрайс",
            "ДельтаОстатка",
            "Публикация",
            "СтрокиКаталога",
            "СтрокиПрайса",
            "Комментарий");

        var duplicateNotes = report.Duplicates
            .GroupBy(d => d.Sku, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => string.Join(" ", g.Select(d =>
                    $"{d.Dataset}, строки {string.Join(", ", d.Lines)}: {d.Details} " +
                    (d.Kind == DuplicateKind.Identical ? "Учтён один раз." : "Отправлен на проверку."))),
                StringComparer.Ordinal);

        foreach (var result in report.Results)
        {
            var note = duplicateNotes.GetValueOrDefault(result.Sku, "");
            AppendRow(
                sb,
                Category(result),
                result.Sku,
                result.Name,
                result.Catalog is null ? "" : Values.Money(result.Catalog.UnitPrice),
                result.Price is null ? "" : Values.Money(result.Price.UnitPrice),
                result.Catalog is null || result.Price is null ? "" : Values.SignedMoney(result.PriceDelta),
                result.Catalog?.StockUnits.ToString() ?? "",
                result.Price?.StockUnits.ToString() ?? "",
                result.Catalog is null || result.Price is null ? "" : Values.SignedInt(result.StockDelta),
                Publication(result),
                string.Join(", ", result.CatalogLines),
                string.Join(", ", result.PriceLines),
                note);
        }

        foreach (var review in report.Reviews)
        {
            var note = duplicateNotes.GetValueOrDefault(review.Sku, "");
            var comment = string.Join("; ", review.Reasons.Concat(review.Details));
            if (note.Length > 0)
                comment = comment.Length > 0 ? $"{note} {comment}" : note;

            AppendRow(
                sb,
                "На проверке",
                review.Sku,
                review.Name ?? "",
                review.CatalogPrice is null ? "" : Values.Money(review.CatalogPrice.Value),
                "",
                "",
                review.CatalogStock?.ToString() ?? "",
                "",
                "",
                "на проверке",
                string.Join(", ", review.CatalogLines),
                string.Join(", ", review.PriceLines),
                comment);
        }

        return sb.ToString();
    }

    private static string Category(SkuResult result)
    {
        if (result.IsNew)
            return "Новая позиция";
        if (result.IsMissingInPriceList)
            return "Нет в прайсе";
        if (result.IsUnchanged)
            return "Без изменений";
        if (result.HasPriceChange && result.HasStockChange)
            return "Изменение цены и наличия";
        if (result.HasPriceChange)
            return "Изменение цены";

        return "Изменение наличия";
    }

    private static string Publication(SkuResult result)
    {
        if (result.Price is null)
            return "нет данных";

        return result.IsAvailableForPublication ? "доступен" : "недоступен";
    }

    private static void AppendRow(StringBuilder sb, params string[] fields)
    {
        sb.AppendLine(string.Join(";", fields.Select(CsvField)));
    }

    private static string CsvField(string? value)
    {
        value ??= "";

        if (value.Contains(';') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

        return value;
    }
}
