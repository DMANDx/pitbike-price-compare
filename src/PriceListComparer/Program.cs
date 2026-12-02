using System.Text;
using PriceListComparer;

Console.OutputEncoding = Encoding.UTF8;

if (args.Any(a => a is "-h" or "--help"))
{
    Console.WriteLine(CliOptions.HelpText);
    return 0;
}

try
{
    var options = CliOptions.Parse(args);
    var catalogRows = CsvReader.Read(options.CatalogPath);
    var priceRows = CsvReader.Read(options.PricesPath);

    var report = ReportBuilder.Build(
        catalogRows,
        priceRows,
        options.CatalogPath,
        options.PricesPath);

    Directory.CreateDirectory(options.OutputDirectory);

    var markdown = MarkdownReportWriter.Write(report);
    var csv = CsvReportWriter.Write(report);

    var reportPath = Path.Combine(options.OutputDirectory, "report.md");
    var csvPath = Path.Combine(options.OutputDirectory, "report.csv");
    var logPath = Path.Combine(options.OutputDirectory, "run-output.txt");

    File.WriteAllText(reportPath, markdown, new UTF8Encoding(false));
    File.WriteAllText(csvPath, csv, new UTF8Encoding(true));
    File.WriteAllText(logPath, markdown, new UTF8Encoding(false));

    Console.WriteLine(markdown);
    Console.Error.WriteLine($"Отчёт: {Path.GetFullPath(reportPath)}");
    Console.Error.WriteLine($"CSV:    {Path.GetFullPath(csvPath)}");

    return report.Reviews.Count > 0 ? 2 : 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Ошибка: {ex.Message}");
    return 1;
}
