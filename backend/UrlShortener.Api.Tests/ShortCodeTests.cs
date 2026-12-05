using System.Text.RegularExpressions;
using UrlShortener.Api.Services;

namespace UrlShortener.Api.Tests;

public sealed partial class ShortCodeTests
{
    private const int SampledCodeCount = 1000;

    [GeneratedRegex("^[a-z0-9]{8}$")]
    private static partial Regex GetGeneratedCodePattern();

    [Fact]
    public void GeneratedCodes_AreEightLowercaseBase36Characters()
    {
        var shortCodeGenerator = new RandomShortCodeGenerator();

        var generatedCodes = Enumerable.Range(0, SampledCodeCount).Select(_ => shortCodeGenerator.GenerateCode()).ToList();

        Assert.All(generatedCodes, generatedCode => Assert.Matches(GetGeneratedCodePattern(), generatedCode));
        Assert.Equal(SampledCodeCount, generatedCodes.Distinct().Count());
    }
}
