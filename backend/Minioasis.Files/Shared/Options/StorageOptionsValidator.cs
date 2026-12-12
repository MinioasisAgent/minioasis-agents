using Microsoft.Extensions.Options;

namespace Minioasis.Files.Shared.Options;

/// <summary>
/// Refuses settings that are missing, blank, or malformed. A message names the setting and never its value.
/// </summary>
internal sealed class StorageOptionsValidator : IValidateOptions<StorageOptions>
{
    /// <summary>The only host to which plain http is accepted (brief 012, decision 4).</summary>
    private const string LoopbackHost = "127.0.0.1";

    public ValidateOptionsResult Validate(string? name, StorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var failures = new List<string>();
        if (string.IsNullOrWhiteSpace(options.Url))
        {
            failures.Add($"{StorageOptions.UrlSetting} is missing or blank.");
        }
        else if (!IsValidUrl(options.Url))
        {
            failures.Add(
                $"{StorageOptions.UrlSetting} must be an absolute https URL without a user name, password, query, " +
                "or fragment, such as https://storage.example.org/s3. http is accepted only for 127.0.0.1, such as " +
                "http://127.0.0.1:5100/s3.");
        }

        if (string.IsNullOrWhiteSpace(options.AccessKeyId))
        {
            failures.Add($"{StorageOptions.AccessKeyIdSetting} is missing or blank.");
        }

        if (string.IsNullOrWhiteSpace(options.SecretAccessKey))
        {
            failures.Add($"{StorageOptions.SecretAccessKeySetting} is missing or blank.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static bool IsValidUrl(string text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var uri)
        && IsAllowedScheme(uri)
        && uri.UserInfo.Length == 0
        && uri.Query.Length == 0
        && uri.Fragment.Length == 0
        && !text.Contains('?', StringComparison.Ordinal)
        && !text.Contains('#', StringComparison.Ordinal);

    // HTTP is permitted only on loopback
    private static bool IsAllowedScheme(Uri uri) =>
        uri.Scheme == Uri.UriSchemeHttps
        || (uri.Scheme == Uri.UriSchemeHttp && string.Equals(uri.Host, LoopbackHost, StringComparison.Ordinal));
}
