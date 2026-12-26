using Fems.Infrastructure.Persistence;

namespace Fems.UnitTests;

public class UtcDateTimeConverterTests
{
    private readonly UtcDateTimeConverter _converter = new();

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Write_TimeThatIsNotUtc_IsRefused(DateTimeKind kind)
    {
        var write = () => _converter.ConvertToProvider(new DateTime(2026, 1, 10, 9, 0, 0, kind));

        write.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Read_TimeFromDatabase_IsMarkedAsUtc()
    {
        var read = (DateTime)_converter.ConvertFromProvider(new DateTime(2026, 1, 10, 9, 0, 0))!;

        read.Should().Be(new DateTime(2026, 1, 10, 9, 0, 0)).And.BeIn(DateTimeKind.Utc);
    }
}
