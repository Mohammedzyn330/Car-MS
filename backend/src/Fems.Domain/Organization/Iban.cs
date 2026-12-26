namespace Fems.Domain.Organization;

/// <summary>Finds typing mistakes in a bank account number with its built-in check digits (ISO 13616).</summary>
public static class Iban
{
    private const int SaudiLength = 24;

    public static string Clean(string iban) => iban.Replace(" ", "").ToUpperInvariant();

    public static bool IsValid(string cleanIban)
    {
        if (cleanIban.Length is < 15 or > 34 || !cleanIban.All(char.IsAsciiLetterOrDigit)) return false;
        if (!char.IsAsciiLetter(cleanIban[0]) || !char.IsAsciiLetter(cleanIban[1])) return false;
        if (cleanIban.StartsWith("SA") && cleanIban.Length != SaudiLength) return false;

        var remainder = 0;
        foreach (var c in cleanIban[4..] + cleanIban[..4])
        {
            var value = char.IsAsciiDigit(c) ? c - '0' : c - 'A' + 10;
            remainder = (remainder * (value > 9 ? 100 : 10) + value) % 97;
        }

        return remainder == 1;
    }
}
