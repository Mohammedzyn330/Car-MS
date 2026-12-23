using System.Text.RegularExpressions;

namespace Fems.Infrastructure.Logging;

/// <summary>
/// Masks secrets in log text. A safety net only: code should not log secrets in the first place.
/// Prefers hiding too much over leaking part of a value.
/// </summary>
public static partial class SecretRedactor
{
    public const string Mask = "***";

    public static string Redact(string text) =>
        BearerToken().Replace(NamedSecret().Replace(text, "$1" + Mask), "$1" + Mask);

    // The value runs to the next ';', quote or line break, including line breaks escaped in JSON (\r, \n).
    [GeneratedRegex("""((?:password|pwd|secret|token|api[-_]?key)"?\s*[=:]\s*"?)(?:[^;"\\\r\n]|\\\\|\\(?![rn"]))+""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NamedSecret();

    [GeneratedRegex("""(\bBearer\s+)[A-Za-z0-9._~+/=-]+""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BearerToken();
}
