using UrlShortener.Api.Services;

namespace UrlShortener.Api.Tests;

/// <summary>Returns the given codes in order, then repeats the last one.</summary>
public sealed class ScriptedShortCodeGenerator(params string[] scriptedCodes) : IShortCodeGenerator
{
    public int GeneratedCodeCount { get; private set; }

    public string GenerateCode()
    {
        var scriptedCode = scriptedCodes[Math.Min(GeneratedCodeCount, scriptedCodes.Length - 1)];
        GeneratedCodeCount++;
        return scriptedCode;
    }
}
