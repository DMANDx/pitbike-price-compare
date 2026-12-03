namespace PriceListComparer;

internal static class ReportBuilder
{
    private sealed record CatalogCandidate(
        int Line,
        string Sku,
        decimal UnitPrice,
        int StockUnits);

    private sealed record PriceCandidate(
        int Line,
        string Sku,
        string Name,
        decimal PackagePrice,
        int UnitsPerPack,
        int StockPacks,
        decimal UnitPrice,
        int StockUnits);

    public static ComparisonReport Build(
        IReadOnlyList<CsvRow> catalogRows,
        IReadOnlyList<CsvRow> priceRows,
        string catalogFile,
        string pricesFile)
    {
        var reviews = new Dictionary<string, ReviewItem>(StringComparer.Ordinal);
        var duplicates = new List<DuplicateInfo>();

        var catalogCandidates = ParseCatalog(catalogRows, reviews);
        var priceCandidates = ParsePrice(priceRows, reviews);

        var catalog = ConsolidateCatalog(catalogCandidates, reviews, duplicates);
        var price = ConsolidatePrice(priceCandidates, reviews, duplicates);

        // Сохраняем контекст из второго набора для позиций, ушедших на проверку.
        foreach (var review in reviews.Values)
        {
            if (catalog.TryGetValue(review.Sku, out var catalogItem))
            {
                review.CatalogPrice = catalogItem.UnitPrice;
                review.CatalogStock = catalogItem.StockUnits;
                review.CatalogLines.AddRange(catalogItem.SourceLines);
                review.AddDetail(
                    $"Каталог, {LineLabel(JoinLines(catalogItem.SourceLines))}: " +
                    $"{Values.Money(catalogItem.UnitPrice)} ₽/шт, остаток {catalogItem.StockUnits} шт.");
            }

            if (price.TryGetValue(review.Sku, out var priceItem))
            {
                review.Name ??= priceItem.Name;
                review.PriceLines.AddRange(priceItem.SourceLines);
                review.AddDetail(
                    $"Прайс, {LineLabel(JoinLines(priceItem.SourceLines))}: " +
                    $"{Values.Money(priceItem.UnitPrice)} ₽/шт, остаток {priceItem.StockUnits} шт.");
            }
        }

        // Любая ошибка или конфликт исключает артикул из автоматического сравнения.
        foreach (var sku in reviews.Keys)
        {
            catalog.Remove(sku);
            price.Remove(sku);
        }

        foreach (var review in reviews.Values)
        {
            SortDistinct(review.CatalogLines);
            SortDistinct(review.PriceLines);
        }

        var allSkus = new SortedSet<string>(StringComparer.Ordinal);
        allSkus.UnionWith(catalog.Keys);
        allSkus.UnionWith(price.Keys);
        allSkus.UnionWith(reviews.Keys);

        var results = new List<SkuResult>();
        foreach (var sku in allSkus)
        {
            if (reviews.ContainsKey(sku))
                continue;

            catalog.TryGetValue(sku, out var catalogItem);
            price.TryGetValue(sku, out var priceItem);

            if (catalogItem is null && priceItem is null)
                continue;

            results.Add(new SkuResult
            {
                Sku = sku,
                Catalog = catalogItem,
                Price = priceItem
            });
        }

        return new ComparisonReport
        {
            Results = results,
            Reviews = reviews.Values
                .OrderBy(r => r.Sku, StringComparer.Ordinal)
                .ToList(),
            Duplicates = duplicates
                .OrderBy(d => d.Sku, StringComparer.Ordinal)
                .ThenBy(d => d.Lines.FirstOrDefault())
                .ToList(),
            CatalogSkuCount = CountSkus(catalogRows),
            PriceSkuCount = CountSkus(priceRows),
            CatalogFile = catalogFile,
            PricesFile = pricesFile
        };
    }

    private static List<CatalogCandidate> ParseCatalog(
        IReadOnlyList<CsvRow> rows,
        Dictionary<string, ReviewItem> reviews)
    {
        var candidates = new List<CatalogCandidate>();

        foreach (var row in rows)
        {
            if (row.Fields.All(string.IsNullOrWhiteSpace))
                continue;

            var fields = row.Fields;
            var sku = Values.NormalizeSku(Field(fields, 0));
            var errors = new List<string>();

            if (sku.Length == 0)
                errors.Add("пустой артикул");
            if (fields.Count != 3)
                errors.Add($"ожидалось 3 колонки, получено {fields.Count}");

            var hasPrice = Values.TryParseDecimal(Field(fields, 1), out var price);
            if (!hasPrice)
            {
                errors.Add(string.IsNullOrWhiteSpace(Field(fields, 1))
                    ? "пустая цена"
                    : $"цена «{Field(fields, 1).Trim()}» не является числом");
            }
            else if (price <= 0)
            {
                errors.Add("цена должна быть больше нуля");
            }

            var hasStock = Values.TryParseInt(Field(fields, 2), out var stock);
            if (!hasStock)
            {
                errors.Add(string.IsNullOrWhiteSpace(Field(fields, 2))
                    ? "пустой остаток"
                    : $"остаток «{Field(fields, 2).Trim()}» не является целым числом");
            }
            else if (stock < 0)
            {
                errors.Add("остаток не может быть отрицательным");
            }

            if (errors.Count > 0)
            {
                var reasons = new List<string>();
                if (sku.Length == 0)
                    reasons.Add("Пустой артикул");
                if (fields.Count != 3)
                    reasons.Add("Неверное число колонок");
                if (!hasPrice)
                    reasons.Add(string.IsNullOrWhiteSpace(Field(fields, 1))
                        ? "Пустая цена"
                        : "Некорректная цена");
                else if (price <= 0)
                    reasons.Add("Цена ≤ 0");
                if (!hasStock)
                    reasons.Add(string.IsNullOrWhiteSpace(Field(fields, 2))
                        ? "Пустой остаток"
                        : "Некорректный остаток");
                else if (stock < 0)
                    reasons.Add("Отрицательный остаток");

                var review = GetOrCreate(reviews, sku);
                review.CatalogLines.Add(row.Line);
                foreach (var reason in reasons)
                    review.AddReason(reason);
                review.AddDetail($"Строка {row.Line}: {string.Join("; ", errors)}.");
                continue;
            }

            candidates.Add(new CatalogCandidate(
                row.Line,
                sku,
                Values.RoundMoney(price),
                stock));
        }

        return candidates;
    }

    private static List<PriceCandidate> ParsePrice(
        IReadOnlyList<CsvRow> rows,
        Dictionary<string, ReviewItem> reviews)
    {
        var candidates = new List<PriceCandidate>();

        foreach (var row in rows)
        {
            if (row.Fields.All(string.IsNullOrWhiteSpace))
                continue;

            var fields = row.Fields;
            var sku = Values.NormalizeSku(Field(fields, 0));
            var name = Field(fields, 1).Trim();
            var errors = new List<string>();

            if (sku.Length == 0)
                errors.Add("пустой артикул");
            if (fields.Count != 5)
                errors.Add($"ожидалось 5 колонок, получено {fields.Count}");
            if (name.Length == 0)
                errors.Add("пустое название");

            var hasPrice = Values.TryParseDecimal(Field(fields, 2), out var packagePrice);
            if (!hasPrice)
            {
                errors.Add(string.IsNullOrWhiteSpace(Field(fields, 2))
                    ? "пустая цена упаковки"
                    : $"цена упаковки «{Field(fields, 2).Trim()}» не является числом");
            }
            else if (packagePrice <= 0)
            {
                errors.Add("цена упаковки должна быть больше нуля");
            }

            var hasPack = Values.TryParseInt(Field(fields, 3), out var unitsPerPack);
            if (!hasPack)
            {
                errors.Add(string.IsNullOrWhiteSpace(Field(fields, 3))
                    ? "пустое количество штук в упаковке"
                    : $"количество штук в упаковке «{Field(fields, 3).Trim()}» не является целым числом");
            }
            else if (unitsPerPack <= 0)
            {
                errors.Add("нулевая упаковка: цена и остаток в штуках не рассчитываются");
            }

            var hasStock = Values.TryParseInt(Field(fields, 4), out var stockPacks);
            if (!hasStock)
            {
                errors.Add(string.IsNullOrWhiteSpace(Field(fields, 4))
                    ? "пустой остаток упаковок"
                    : $"остаток упаковок «{Field(fields, 4).Trim()}» не является целым числом");
            }
            else if (stockPacks < 0)
            {
                errors.Add("остаток упаковок не может быть отрицательным");
            }

            if (errors.Count > 0)
            {
                var reasons = new List<string>();
                if (sku.Length == 0)
                    reasons.Add("Пустой артикул");
                if (fields.Count != 5)
                    reasons.Add("Неверное число колонок");
                if (name.Length == 0)
                    reasons.Add("Пустое название");
                if (!hasPrice)
                    reasons.Add(string.IsNullOrWhiteSpace(Field(fields, 2))
                        ? "Пустая цена упаковки"
                        : "Некорректная цена упаковки");
                else if (packagePrice <= 0)
                    reasons.Add("Цена упаковки ≤ 0");
                if (!hasPack)
                    reasons.Add(string.IsNullOrWhiteSpace(Field(fields, 3))
                        ? "Пустая упаковка"
                        : "Некорректная упаковка");
                else if (unitsPerPack <= 0)
                    reasons.Add("Нулевая упаковка");
                if (!hasStock)
                    reasons.Add(string.IsNullOrWhiteSpace(Field(fields, 4))
                        ? "Пустой остаток упаковок"
                        : "Некорректный остаток упаковок");
                else if (stockPacks < 0)
                    reasons.Add("Отрицательный остаток упаковок");

                var review = GetOrCreate(reviews, sku);
                review.PriceLines.Add(row.Line);
                foreach (var reason in reasons)
                    review.AddReason(reason);
                review.AddDetail($"Строка {row.Line}: {string.Join("; ", errors)}.");

                if (!hasPrice)
                    review.AddDetail("Без цены упаковки цена за штуку не рассчитывается.");

                continue;
            }

            var stockUnitsLong = (long)stockPacks * unitsPerPack;
            if (stockUnitsLong > int.MaxValue)
            {
                var review = GetOrCreate(reviews, sku);
                review.PriceLines.Add(row.Line);
                review.AddReason("Слишком большой остаток");
                review.AddDetail(
                    $"Строка {row.Line}: {stockPacks} уп. × {unitsPerPack} шт. превышает допустимый остаток.");
                continue;
            }

            candidates.Add(new PriceCandidate(
                row.Line,
                sku,
                name,
                packagePrice,
                unitsPerPack,
                stockPacks,
                Values.RoundMoney(packagePrice / unitsPerPack),
                (int)stockUnitsLong));
        }

        return candidates;
    }

    private static Dictionary<string, CatalogItem> ConsolidateCatalog(
        IReadOnlyList<CatalogCandidate> candidates,
        Dictionary<string, ReviewItem> reviews,
        List<DuplicateInfo> duplicates)
    {
        var result = new Dictionary<string, CatalogItem>(StringComparer.Ordinal);

        foreach (var group in candidates.GroupBy(c => c.Sku, StringComparer.Ordinal))
        {
            var lines = group.Select(c => c.Line).Distinct().OrderBy(x => x).ToList();
            var variants = group
                .GroupBy(c => new { c.UnitPrice, c.StockUnits })
                .ToList();

            if (variants.Count == 1)
            {
                if (lines.Count > 1)
                {
                    duplicates.Add(new DuplicateInfo(
                        group.Key,
                        "каталог",
                        DuplicateKind.Identical,
                        lines,
                        "Строки совпадают по цене и остатку."));
                }

                result[group.Key] = new CatalogItem(
                    group.Key,
                    variants[0].Key.UnitPrice,
                    variants[0].Key.StockUnits,
                    lines);
                continue;
            }

            var differences = new List<string>();
            if (group.Select(c => c.UnitPrice).Distinct().Count() > 1)
                differences.Add("цена");
            if (group.Select(c => c.StockUnits).Distinct().Count() > 1)
                differences.Add("остаток");

            duplicates.Add(new DuplicateInfo(
                group.Key,
                "каталог",
                DuplicateKind.Conflict,
                lines,
                differences.Count == 0
                    ? "Значения различаются."
                    : $"Различаются: {string.Join(", ", differences)}."));

            var review = GetOrCreate(reviews, group.Key);
            review.AddReason("Конфликтующие строки каталога");
            review.CatalogLines.AddRange(lines);

            foreach (var variant in variants)
            {
                var variantLines = string.Join(", ", variant.Select(c => c.Line).OrderBy(x => x));
                review.AddDetail(
                    $"{LineLabel(variantLines, atStart: true)}: {Values.Money(variant.Key.UnitPrice)} ₽/шт, " +
                    $"остаток {variant.Key.StockUnits} шт.");
            }
        }

        return result;
    }

    private static Dictionary<string, PriceItem> ConsolidatePrice(
        IReadOnlyList<PriceCandidate> candidates,
        Dictionary<string, ReviewItem> reviews,
        List<DuplicateInfo> duplicates)
    {
        var result = new Dictionary<string, PriceItem>(StringComparer.Ordinal);

        foreach (var group in candidates.GroupBy(c => c.Sku, StringComparer.Ordinal))
        {
            var lines = group.Select(c => c.Line).Distinct().OrderBy(x => x).ToList();
            var variants = group
                .GroupBy(c => new { c.Name, c.UnitPrice, c.UnitsPerPack, c.StockUnits })
                .ToList();

            if (variants.Count == 1)
            {
                if (lines.Count > 1)
                {
                    duplicates.Add(new DuplicateInfo(
                        group.Key,
                        "прайс",
                        DuplicateKind.Identical,
                        lines,
                        "Строки совпадают по названию, цене и остатку."));
                }

                var first = variants[0].First();
                result[group.Key] = new PriceItem(
                    group.Key,
                    first.Name,
                    first.UnitPrice,
                    first.UnitsPerPack,
                    first.StockUnits,
                    lines);
                continue;
            }

            var differences = new List<string>();
            if (group.Select(c => c.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
                differences.Add("название");
            if (group.Select(c => c.UnitPrice).Distinct().Count() > 1 ||
                group.Select(c => c.PackagePrice).Distinct().Count() > 1)
                differences.Add("цена");
            if (group.Select(c => c.UnitsPerPack).Distinct().Count() > 1)
                differences.Add("упаковка");
            if (group.Select(c => c.StockUnits).Distinct().Count() > 1 ||
                group.Select(c => c.StockPacks).Distinct().Count() > 1)
                differences.Add("остаток");

            duplicates.Add(new DuplicateInfo(
                group.Key,
                "прайс",
                DuplicateKind.Conflict,
                lines,
                differences.Count == 0
                    ? "Значения различаются."
                    : $"Различаются: {string.Join(", ", differences)}."));

            var review = GetOrCreate(reviews, group.Key);
            review.AddReason("Конфликтующие строки прайса");
            review.PriceLines.AddRange(lines);

            foreach (var variant in variants)
            {
                var variantLines = string.Join(", ", variant.Select(c => c.Line).OrderBy(x => x));
                var item = variant.First();
                review.AddDetail(
                    $"{LineLabel(variantLines, atStart: true)}: {Values.Money(item.PackagePrice)} ₽/уп. × {item.UnitsPerPack} шт. " +
                    $"= {Values.Money(item.UnitPrice)} ₽/шт, остаток {item.StockPacks} уп. × " +
                    $"{item.UnitsPerPack} = {item.StockUnits} шт.");
            }
        }

        return result;
    }

    private static ReviewItem GetOrCreate(Dictionary<string, ReviewItem> reviews, string sku)
    {
        if (reviews.TryGetValue(sku, out var review))
            return review;

        review = new ReviewItem { Sku = sku };
        reviews.Add(sku, review);
        return review;
    }

    private static int CountSkus(IReadOnlyList<CsvRow> rows) =>
        rows.Select(row => Values.NormalizeSku(Field(row.Fields, 0)))
            .Where(sku => sku.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Count();

    private static string Field(IReadOnlyList<string> fields, int index) =>
        index < fields.Count ? fields[index] : "";

    private static string JoinLines(IEnumerable<int> lines) =>
        string.Join(", ", lines.Distinct().OrderBy(x => x));

    private static string LineLabel(string lines, bool atStart = false)
    {
        var word = lines.Contains(',') ? "строки" : "строка";
        if (atStart)
            word = char.ToUpperInvariant(word[0]) + word[1..];

        return $"{word} {lines}";
    }

    private static void SortDistinct(List<int> lines)
    {
        var sorted = lines.Distinct().OrderBy(x => x).ToList();
        lines.Clear();
        lines.AddRange(sorted);
    }
}
