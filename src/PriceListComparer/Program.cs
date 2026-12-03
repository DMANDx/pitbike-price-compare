using System.Text;
using PriceListComparer;

Console.OutputEncoding = Encoding.UTF8;
Console.Title = "Сравнение каталога и прайса";

try
{
    var options = RunOptions.Create();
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

    var log = new StringWriter();
    ConsoleReportWriter.Write(log, report, reportPath, csvPath);

    File.WriteAllText(reportPath, markdown, new UTF8Encoding(false));
    File.WriteAllText(csvPath, csv, new UTF8Encoding(true));
    File.WriteAllText(logPath, log.ToString(), new UTF8Encoding(false));

    Console.Write(log.ToString());

    Console.WriteLine();
    Console.WriteLine("Готово.");
    Console.WriteLine("Нажмите Enter, чтобы закрыть окно...");
    Console.ReadLine();

    return report.Reviews.Count > 0 ? 2 : 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Ошибка: {ex.Message}");
    Console.WriteLine();
    Console.WriteLine("Нажмите Enter, чтобы закрыть окно...");
    Console.ReadLine();
    return 1;
}
