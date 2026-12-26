using Fems.Domain.Organization;

namespace Fems.UnitTests;

public class IbanTests
{
    [Theory]
    [InlineData("SA03 8000 0000 6080 1016 7519", true)] // The published example for Saudi Arabia.
    [InlineData("sa0380000000608010167519", true)]
    [InlineData("AE07 0331 2345 6789 0123 456", true)]
    [InlineData("SA0380000000608010167518", false)] // One wrong digit.
    [InlineData("SA0380000000608010165719", false)] // Two digits swapped.
    [InlineData("SA038000000060801016751", false)] // One digit missing.
    [InlineData("0380000000608010167519SA", false)]
    [InlineData("", false)]
    public void IsValid_FindsTypingMistakes(string iban, bool expected) =>
        Iban.IsValid(Iban.Clean(iban)).Should().Be(expected);
}
