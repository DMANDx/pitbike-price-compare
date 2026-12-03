namespace PriceListComparer;

internal sealed record RunOptions(string CatalogPath, string PricesPath, string OutputDirectory)
{
    public static RunOptions Create()
    {
        var root = ResolveRoot();

        return new RunOptions(
            Path.Combine(root, "data", "catalog.csv"),
            Path.Combine(root, "data", "prices.csv"),
            Path.Combine(root, "out"));
    }

    private static string ResolveRoot()
    {
        // Запуск из исходников: data/ лежит в текущей папке проекта.
        var current = Directory.GetCurrentDirectory();
        if (File.Exists(Path.Combine(current, "data", "catalog.csv")))
            return current;

        // Запуск exe: data/ лежит рядом с программой.
        return AppContext.BaseDirectory;
    }
}
