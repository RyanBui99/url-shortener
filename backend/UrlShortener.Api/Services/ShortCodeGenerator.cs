using System.Security.Cryptography;

namespace UrlShortener.Api.Services;

public interface IShortCodeGenerator
{
    string GenerateCode();
}

public sealed class RandomShortCodeGenerator : IShortCodeGenerator
{
    public const int GeneratedCodeLength = 8;

    private const string LowercaseBase36Alphabet = "abcdefghijklmnopqrstuvwxyz0123456789";

    public string GenerateCode() => RandomNumberGenerator.GetString(LowercaseBase36Alphabet, GeneratedCodeLength);
}
