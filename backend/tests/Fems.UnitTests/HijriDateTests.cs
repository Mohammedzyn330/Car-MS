using Fems.Infrastructure.Vehicles;

namespace Fems.UnitTests;

public class HijriDateTests
{
    [Theory]
    [InlineData("1448-11-01", "2027-04-08")]
    [InlineData("1448/08/02", "2027-01-10")]
    [InlineData(" 1441-08-01 ", "2020-03-25")]
    [InlineData("2027-04-21", "2027-04-21")]
    [InlineData("2028-02-29", "2028-02-29")]
    public void Parse_ReadsHijriAndGregorian(string text, string expected) =>
        HijriDate.Parse(text).Should().Be(DateOnly.Parse(expected));

    [Theory]
    [InlineData("1448-02-31")] // No Hijri month has 31 days.
    [InlineData("1448-13-01")]
    [InlineData("1448-01-00")]
    [InlineData("2027-02-29")]
    [InlineData("0000-01-01")]
    [InlineData("1600-01-01")]
    [InlineData("14-11-1448")]
    [InlineData("soon")]
    [InlineData("")]
    public void Parse_RefusesWhatIsNoDay(string text) => HijriDate.Parse(text).Should().BeNull();
}
