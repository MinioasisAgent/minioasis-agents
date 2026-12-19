using Microsoft.Extensions.Options;

namespace Minioasis.Api.Authentication.Options;

/// <summary>
/// Refuses settings that are missing, blank, or malformed (brief 002, part 3). A message names the setting and never
/// its value. For a malformed email address, it names the entry's position in the list.
/// </summary>
internal sealed class CloudflareAccessOptionsValidator : IValidateOptions<CloudflareAccessOptions>
{
    public ValidateOptionsResult Validate(string? name, CloudflareAccessOptions options)
    {
        var failures = new List<string>();
        if (string.IsNullOrWhiteSpace(options.TeamDomain))
        {
            failures.Add($"{CloudflareAccessOptions.TeamDomainSetting} is missing or blank.");
        }
        // Uri.UserInfo is empty both without a user-info part and with an empty one, as in https://@host, so the text is
        // also checked for @. A valid team domain has no path, query, or fragment, so it can hold an @ only in a
        // user-info part.
        else if (!Uri.TryCreate(options.TeamDomain, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length != 0
            || options.TeamDomain.Contains('@', StringComparison.Ordinal)
            || uri.AbsolutePath != "/"
            || uri.Query.Length != 0
            || uri.Fragment.Length != 0
            || options.TeamDomain.Contains('?', StringComparison.Ordinal)
            || options.TeamDomain.Contains('#', StringComparison.Ordinal))
        {
            failures.Add(
                $"{CloudflareAccessOptions.TeamDomainSetting} must be an absolute https URL without a user name, " +
                "password, path, query, or fragment, such as https://<team>.cloudflareaccess.com.");
        }

        if (string.IsNullOrWhiteSpace(options.Audience))
        {
            failures.Add($"{CloudflareAccessOptions.AudienceSetting} is missing or blank.");
        }

        if (options.Emails.Count == 0)
        {
            failures.Add($"{CloudflareAccessOptions.EmailSetting} is missing or blank.");
        }

        for (var index = 0; index < options.Emails.Count; index++)
        {
            if (IsMalformedEmail(options.Emails[index]))
            {
                failures.Add(
                    $"Entry {index + 1} of {CloudflareAccessOptions.EmailSetting} is not one email address: exactly one @ " +
                    "with text on both sides, and no space.");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static bool IsMalformedEmail(string email) =>
        email.Count(character => character == '@') != 1
        || email[0] == '@'
        || email[^1] == '@'
        || email.Any(char.IsWhiteSpace);
}
