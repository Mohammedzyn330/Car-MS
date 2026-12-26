using Fems.Domain.Vehicles;

namespace Fems.UnitTests;

public class PlateTests
{
    [Theory]
    [InlineData("1234 ABC", "1234ABC")]
    [InlineData(" 1234-abc ", "1234ABC")]
    [InlineData("١٢٣٤ أبج", "1234أبج")]
    [InlineData(" - ", "")]
    public void PlateKey_IsTheSame_HoweverThePlateIsWritten(string plate, string key) =>
        Vehicle.ToPlateKey(plate).Should().Be(key);
}
