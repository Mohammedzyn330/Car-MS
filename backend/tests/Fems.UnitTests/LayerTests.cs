using System.Xml.Linq;
using System.Runtime.CompilerServices;

namespace Fems.UnitTests;

/// <summary>Keeps the layers pointing inwards: Api and Infrastructure → Application → Domain.</summary>
public class LayerTests
{
    [Theory]
    [InlineData("Fems.Domain", new string[0])]
    [InlineData("Fems.Application", new[] { "Fems.Domain" })]
    [InlineData("Fems.Infrastructure", new[] { "Fems.Application", "Fems.Domain" })]
    public void Project_References_OnlyInnerLayers(string project, string[] allowed)
    {
        var file = Path.Combine(SourceFolder(), project, $"{project}.csproj");

        var references = XDocument.Load(file).Descendants("ProjectReference")
            .Select(r => r.Attribute("Include")!.Value.Split('\\', '/')[^1].Replace(".csproj", ""));

        references.Should().BeSubsetOf(allowed);
    }

    private static string SourceFolder([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "src"));
}
