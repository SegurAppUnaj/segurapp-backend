namespace SegurAppApi.Helpers;

public static class KeywordWordNormalizer
{
    public static string Normalize(string? word) =>
        word?.Trim().ToLowerInvariant() ?? string.Empty;
}
