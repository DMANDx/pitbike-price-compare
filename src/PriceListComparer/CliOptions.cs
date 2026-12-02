namespace PriceListComparer;

internal sealed record CliOptions(string CatalogPath, string PricesPath, string OutputDirectory)
{
    public const string HelpText = """
        Сравнение текущего каталога с прайсом поставщика.

        Использование:
          dotnet run --project src/PriceListComparer -- [параметры]

        Параметры:
          --catalog <путь>   CSV текущего каталога (по умолчанию data/catalog.csv)
          --prices <путь>    CSV прайса поставщика (по умолчанию data/prices.csv)
          --out <каталог>    Каталог для report.md и report.csv (по умолчанию out)
          -h, --help         Показать эту справку

        Формат CSV — без заголовков, разделитель «;», кодировка UTF-8.
        Каталог:  артикул;цена за штуку;остаток в штуках
        Прайс:    артикул;название;цена упаковки;штук в упаковке;остаток упаковок
        """;

    public static CliOptions Parse(string[] args)
    {
        var catalog = "data/catalog.csv";
        var prices = "data/prices.csv";
        var output = "out";

        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--catalog":
                    catalog = RequireValue(args, ref i, "--catalog");
                    break;
                case "--prices":
                    prices = RequireValue(args, ref i, "--prices");
                    break;
                case "--out":
                    output = RequireValue(args, ref i, "--out");
                    break;
                default:
                    throw new ArgumentException($"Неизвестный аргумент «{args[i]}». Используйте --help.");
            }
        }

        return new CliOptions(catalog, prices, output);
    }

    private static string RequireValue(string[] args, ref int index, string option)
    {
        if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException($"Для параметра {option} не указано значение.");

        index++;
        return args[index];
    }
}
