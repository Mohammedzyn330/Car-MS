using Fems.Infrastructure.Logging;

namespace Fems.UnitTests;

public class SecretRedactorTests
{
    [Theory]
    [InlineData("Server=x;Password=abc 1,2&3;Database=y", "Server=x;Password=***;Database=y")]
    [InlineData("Server=x;Pwd=abc", "Server=x;Pwd=***")]
    [InlineData("""{"password":"abc","name":"Sara"}""", """{"password":"***","name":"Sara"}""")]
    [InlineData("""{"@x":"Password=a\\b\r\n   at Fems.Api"}""", """{"@x":"Password=***\r\n   at Fems.Api"}""")]
    [InlineData("api_key: abc", "api_key: ***")]
    [InlineData("Authorization: Bearer ab.cd-ef", "Authorization: Bearer ***")]
    public void Redact_TextWithSecret_MasksOnlyTheValue(string text, string expected) =>
        SecretRedactor.Redact(text).Should().Be(expected);

    [Fact]
    public void Redact_TextWithoutSecret_IsUnchanged() =>
        SecretRedactor.Redact("Request GET /api/health took 5 ms").Should().Be("Request GET /api/health took 5 ms");
}
