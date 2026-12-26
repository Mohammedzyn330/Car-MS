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
    [InlineData("""{"@x":"body {\"password\":\"abc\",\"a\":1}"}""", """{"@x":"body {\"password\":\"***\",\"a\":1}"}""")]
    [InlineData("""{"@x":"Password=\"a;b\";Database=y"}""", """{"@x":"Password=\"***\";Database=y"}""")]
    [InlineData("""{"password":"a\"b","name":"Sara"}""", """{"password":"***","name":"Sara"}""")]
    [InlineData("Password=\"a;b\";Database=y", "Password=\"***\";Database=y")]
    [InlineData("Password='a;b';Database=y", "Password='***';Database=y")]
    [InlineData("""{"PasswordHash":"abc"}""", """{"PasswordHash":"***"}""")]
    [InlineData("Authorization: Basic YWJjOmRlZg==", "Authorization: Basic ***")]
    [InlineData("Cookie: a=1; session=abc", "Cookie: ***")]
    public void Redact_TextWithSecret_MasksOnlyTheValue(string text, string expected) =>
        SecretRedactor.Redact(text).Should().Be(expected);

    [Fact]
    public void Redact_TextWithoutSecret_IsUnchanged() =>
        SecretRedactor.Redact("Request GET /api/health took 5 ms").Should().Be("Request GET /api/health took 5 ms");
}
