using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Patrons.UseCases;
using System.Globalization;
using Xunit;

namespace Minioasis.Api.Tests;

public sealed class StartupTests
{
    [Fact]
    public async Task Starts_with_valid_settings()
    {
        await using var factory = new ApiTestHostFactory();

        Assert.NotNull(factory.Server);
    }

    [Theory]
    [InlineData("MINIOASIS_KOHA_BASE_URL", null)]
    [InlineData("MINIOASIS_KOHA_BASE_URL", "http://koha.internal")]
    [InlineData("MINIOASIS_KOHA_CLIENT_ID", " ")]
    [InlineData("MINIOASIS_KOHA_CLIENT_SECRET", "")]
    [InlineData("MINIOASIS_KOHA_LIBRARY_ID", null)]
    [InlineData("MINIOASIS_KOHA_LIBRARY_ID", "")]
    [InlineData("MINIOASIS_KOHA_LIBRARY_ID", "koha.internal")]
    public async Task Refuses_to_start_with_a_bad_koha_setting_and_names_it_without_its_value(string setting, string? value)
    {
        await using var factory = new ApiTestHostFactory(settings: new Dictionary<string, string?> { [setting] = value });

        var exception = Assert.ThrowsAny<Exception>(() => factory.Server);

        // The host logs the cause before it stops. Under load, the test factory sometimes throws an
        // ObjectDisposedException in place of that cause, so the test reads the cause from the log.
        var cause = Assert.Single(factory.Logs.Entries, entry => entry.Exception is OptionsValidationException).Exception!;
        Assert.Contains(setting, cause.Message, StringComparison.Ordinal);
        foreach (var text in new[] { cause.ToString(), exception.ToString() })
        {
            Assert.DoesNotContain("koha.internal", text, StringComparison.Ordinal);
            Assert.DoesNotContain("test-secret", text, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("MINIOASIS_STORAGE_URL", null)]
    [InlineData("MINIOASIS_STORAGE_URL", "http://storage.internal/s3")]
    [InlineData("MINIOASIS_STORAGE_ACCESS_KEY_ID", "")]
    [InlineData("MINIOASIS_STORAGE_SECRET_ACCESS_KEY", " ")]
    public async Task Behavior_012_refuses_to_start_with_a_bad_storage_setting_and_names_it_without_its_value(
        string setting,
        string? value)
    {
        await using var factory = new ApiTestHostFactory(settings: new Dictionary<string, string?> { [setting] = value });

        var exception = Assert.ThrowsAny<Exception>(() => factory.Server);

        var cause = Assert.Single(factory.Logs.Entries, entry => entry.Exception is OptionsValidationException).Exception!;
        Assert.Contains(setting, cause.Message, StringComparison.Ordinal);
        foreach (var text in new[] { cause.ToString(), exception.ToString() })
        {
            Assert.DoesNotContain("storage.internal", text, StringComparison.Ordinal);
            Assert.DoesNotContain("test-storage-secret", text, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Mars/Olympus")]
    [InlineData("Singapore Standard Time")]
    public async Task Brief_028_refuses_to_start_without_an_iana_time_zone_and_names_the_setting(string? value)
    {
        await using var factory = new ApiTestHostFactory(settings: new Dictionary<string, string?> { ["MINIOASIS_TIME_ZONE"] = value });

        Assert.ThrowsAny<Exception>(() => factory.Server);

        var cause = Assert.Single(factory.Logs.Entries, entry => entry.Exception is OptionsValidationException).Exception!;
        Assert.Contains("MINIOASIS_TIME_ZONE", cause.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0.5")]
    [InlineData("10.5")]
    [InlineData("1.255")]
    [InlineData("two")]
    public async Task Rule_039_6_refuses_to_start_without_a_valid_lost_book_price_multiple_and_names_the_setting(string? value)
    {
        await using var factory = new ApiTestHostFactory(
            settings: new Dictionary<string, string?> { ["MINIOASIS_LOST_BOOK_PRICE_MULTIPLE"] = value });

        Assert.ThrowsAny<Exception>(() => factory.Server);

        var cause = Assert.Single(factory.Logs.Entries, entry => entry.Exception is OptionsValidationException).Exception!;
        Assert.Contains("MINIOASIS_LOST_BOOK_PRICE_MULTIPLE", cause.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("1.25")]
    [InlineData("10")]
    public async Task Rule_039_6_the_loans_read_the_multiple_of_the_setting(string value)
    {
        await using var factory = new ApiTestHostFactory(
            settings: new Dictionary<string, string?> { ["MINIOASIS_LOST_BOOK_PRICE_MULTIPLE"] = value });

        var charge = factory.Services.GetRequiredService<LostBookCharge>();

        Assert.Equal(decimal.Parse(value, CultureInfo.InvariantCulture), charge.Multiple);
    }

    /// <summary>
    /// At 20:00 UTC on 23/11/2026 it is already 24/11/2026 in Kuala Lumpur (UTC+8) and still 23/11/2026 in New York.
    /// </summary>
    [Theory]
    [InlineData("Asia/Kuala_Lumpur", 24)]
    [InlineData("America/New_York", 23)]
    public async Task Brief_028_today_is_the_date_in_the_configured_time_zone(string timeZone, int day)
    {
        var clock = new FakeTimeProvider();
        clock.Advance(TimeSpan.FromHours(12));
        await using var factory = new ApiTestHostFactory(
            services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
            },
            settings: new Dictionary<string, string?> { ["MINIOASIS_TIME_ZONE"] = timeZone });

        var calendar = factory.Services.GetRequiredService<LibraryCalendar>();

        Assert.Equal(new DateOnly(2026, 11, day), calendar.Today());
    }

    [Theory]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", null)]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "  ")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "example.cloudflareaccess.com")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "/cdn-cgi/access/certs")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "http://example.cloudflareaccess.com")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "http://localhost:8082")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "ftp://example.cloudflareaccess.com")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "https://example.cloudflareaccess.com/cdn-cgi")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "https://example.cloudflareaccess.com?team=a")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "https://example.cloudflareaccess.com/?")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "https://example.cloudflareaccess.com#keys")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "https://user@example.cloudflareaccess.com")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "https://user:password@example.cloudflareaccess.com")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "https://@example.cloudflareaccess.com")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "https://:@example.cloudflareaccess.com")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_AUDIENCE", null)]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_AUDIENCE", "")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_AUDIENCE", " ")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_EMAILS", null)]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_EMAILS", "")]
    [InlineData("MINIOASIS_CLOUDFLARE_ACCESS_EMAILS", "\t")]
    public async Task Behavior_002_14_refuses_to_start_with_a_bad_cloudflare_access_setting_and_names_it_without_its_value(
        string setting,
        string? value)
    {
        await using var factory = new ApiTestHostFactory(settings: new Dictionary<string, string?> { [setting] = value });

        var exception = Assert.ThrowsAny<Exception>(() => factory.Server);

        var cause = Assert.Single(factory.Logs.Entries, entry => entry.Exception is OptionsValidationException).Exception!;
        Assert.Contains(setting, cause.Message, StringComparison.Ordinal);
        var otherSettings = new[] { "MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN", "MINIOASIS_CLOUDFLARE_ACCESS_AUDIENCE", "MINIOASIS_CLOUDFLARE_ACCESS_EMAILS" }
            .Where(name => name != setting);
        Assert.All(otherSettings, name => Assert.DoesNotContain(name, cause.Message, StringComparison.Ordinal));
        string[] values = string.IsNullOrWhiteSpace(value)
            ? [StaffTokens.Audience, StaffTokens.Email, "example.cloudflareaccess.com"]
            : [value, StaffTokens.Audience, StaffTokens.Email];
        foreach (var text in new[] { cause.ToString(), exception.ToString() })
        {
            Assert.All(values, secret => Assert.DoesNotContain(secret, text, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData(",")]
    [InlineData(" , ,")]
    public async Task Behavior_002_14_refuses_to_start_with_a_staff_email_list_that_holds_no_address(string value)
    {
        await using var factory = new ApiTestHostFactory(
            settings: new Dictionary<string, string?> { ["MINIOASIS_CLOUDFLARE_ACCESS_EMAILS"] = value });

        Assert.ThrowsAny<Exception>(() => factory.Server);

        var cause = Assert.Single(factory.Logs.Entries, entry => entry.Exception is OptionsValidationException).Exception!;
        Assert.Contains("MINIOASIS_CLOUDFLARE_ACCESS_EMAILS is missing or blank.", cause.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("staff", "staff", "1 entry that is")]
    [InlineData("@example.org", "@example.org", "1 entry that is")]
    [InlineData("staff@", "staff@", "1 entry that is")]
    [InlineData("a b@example.org", "a b@example.org", "1 entry that is")]
    [InlineData("staff@@example.org", "staff@@example.org", "1 entry that is")]
    [InlineData("staff@example@org", "staff@example@org", "1 entry that is")]
    [InlineData("a@example.org;b@example.org", "a@example.org", "1 entry that is")]
    [InlineData(StaffTokens.Email + ",someone", "someone", "1 entry that is")]
    [InlineData("someone.else@ , " + StaffTokens.Email, "someone.else@", "1 entry that is")]
    [InlineData("someone.else@ , " + StaffTokens.Email + ", staff", "someone.else@", "2 entries that are")]
    public async Task Behavior_002_14_refuses_to_start_with_a_malformed_staff_email_and_counts_it_without_its_value(
        string value,
        string malformed,
        string count)
    {
        await using var factory = new ApiTestHostFactory(
            settings: new Dictionary<string, string?> { ["MINIOASIS_CLOUDFLARE_ACCESS_EMAILS"] = value });

        Assert.ThrowsAny<Exception>(() => factory.Server);

        var cause = Assert.Single(factory.Logs.Entries, entry => entry.Exception is OptionsValidationException).Exception!;
        Assert.Contains(
            $"MINIOASIS_CLOUDFLARE_ACCESS_EMAILS holds {count} not one email address",
            cause.Message,
            StringComparison.Ordinal);
        Assert.DoesNotContain(malformed, cause.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(StaffTokens.Email, cause.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://example.cloudflareaccess.com")]
    [InlineData("https://example.cloudflareaccess.com/")]
    [InlineData("https://localhost:8443")]
    public async Task Behavior_002_14_starts_with_a_valid_team_domain(string teamDomain)
    {
        await using var factory = new ApiTestHostFactory(
            settings: new Dictionary<string, string?> { ["MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN"] = teamDomain });

        Assert.NotNull(factory.Server);
    }
}
