using System.Globalization;

namespace PriceListComparer;

internal static class Values
{
    public static string NormalizeSku(string? raw) => (raw ?? "").Trim().ToUpperInvariant();

    public static bool TryParseDecimal(string? raw, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var text = raw
            .Trim()
            .Replace("\u00A0", "", StringComparison.Ordinal)
            .Replace(" ", "", StringComparison.Ordinal)
            .Replace("₽", "", StringComparison.Ordinal)
            .Replace("руб.", "", StringComparison.OrdinalIgnoreCase)
            .Replace("руб", "", StringComparison.OrdinalIgnoreCase);

        if (text.Length == 0)
            return false;

        // Поддерживаем и «1 234,56», и «1234.56».
        text = text.Contains(',') && text.Contains('.')
            ? text.Replace(".", "", StringComparison.Ordinal).Replace(',', '.')
            : text.Replace(',', '.');

        return decimal.TryParse(
            text,
            NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint |
            NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
            CultureInfo.InvariantCulture,
            out value);
    }

    public static bool TryParseInt(string? raw, out int value)
    {
        value = 0;
        if (!TryParseDecimal(raw, out var number))
            return false;

        if (number != decimal.Truncate(number) || number < int.MinValue || number > int.MaxValue)
            return false;

        value = (int)number;
        return true;
    }

    public static decimal RoundMoney(decimal value) =>
        decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static string Money(decimal value) =>
        value.ToString("0.00", CultureInfo.InvariantCulture);

    public static string SignedMoney(decimal value) =>
        value.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);

    public static string SignedInt(int value) =>
        value.ToString("+0;-0;0", CultureInfo.InvariantCulture);
}
