using System.Text.RegularExpressions;

namespace ApodApi.Logging;

public static partial class LogRedaction
{
    [GeneratedRegex(@"(api_key=)[^&\s""]*", RegexOptions.IgnoreCase)]
    private static partial Regex ApiKeyPattern();

    /// <summary>Masks the value of any api_key parameter so keys never reach the logs.</summary>
    public static string RedactApiKey(string? value) =>
        string.IsNullOrEmpty(value) ? string.Empty : ApiKeyPattern().Replace(value, "$1***");
}
