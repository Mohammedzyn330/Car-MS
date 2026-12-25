namespace Fems.Domain.Common;

public static class TextKey
{
    /// <summary>
    /// For finding the same number or name however it was written: only letters and digits, in capitals,
    /// Arabic digits as 0 to 9. Empty when nothing is left.
    /// </summary>
    public static string Of(string text) => string.Concat(text
        .Where(char.IsLetterOrDigit)
        .Select(c => char.IsDigit(c) ? (char)('0' + (int)char.GetNumericValue(c)) : char.ToUpperInvariant(c)));
}
