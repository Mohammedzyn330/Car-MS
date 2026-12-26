using System.Text.RegularExpressions;

namespace Fems.Infrastructure.Logging;

/// <summary>
/// Masks secrets in log text. A safety net only: code should not log secrets in the first place.
/// Prefers hiding too much over leaking part of a value.
/// </summary>
public static partial class SecretRedactor
{
    public const string Mask = "***";

    public static string Redact(string text)
    {
        text = NamedSecret().Replace(text, "$1${quote}" + Mask + "${quote}");
        text = Cookies().Replace(text, "$1" + Mask);
        return AuthorizationValue().Replace(text, "$1" + Mask);
    }

    // The log is JSON, so a quote inside a message arrives escaped (\"). A quoted value runs to the same kind of quote;
    // any other value runs to the next ';', quote or line break, including line breaks escaped in JSON (\r, \n).
    [GeneratedRegex("""((?:password|passwd|pwd|secret|token|api[-_]?key)\w*(?:\\*["'])?\s*[=:]\s*)(?:(?<quote>\\*["'])[^\r\n]*?(?<!\\)\k<quote>|(?:\\*["'])?(?:[^;"\\\r\n]|\\\\|\\(?![rn"]))+)""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NamedSecret();

    [GeneratedRegex("""(\b(?:Set-)?Cookie(?:\\*")?\s*[=:]\s*(?:\\*")?)[^"\\\r\n]+""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Cookies();

    [GeneratedRegex("""((?:\bBearer|Authorization\W{1,8}Basic)\s+)[A-Za-z0-9._~+/=-]+""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AuthorizationValue();
}
