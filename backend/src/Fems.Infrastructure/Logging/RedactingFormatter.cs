using Serilog.Events;
using Serilog.Formatting;

namespace Fems.Infrastructure.Logging;

/// <summary>Runs every log line, including exception details, through <see cref="SecretRedactor"/>.</summary>
public sealed class RedactingFormatter(ITextFormatter inner) : ITextFormatter
{
    public void Format(LogEvent logEvent, TextWriter output)
    {
        using var buffer = new StringWriter();
        inner.Format(logEvent, buffer);
        output.Write(SecretRedactor.Redact(buffer.ToString()));
    }
}
