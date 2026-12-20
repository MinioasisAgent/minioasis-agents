using Minioasis.Files.Shared.Options;
using Xunit;

namespace Minioasis.Files.Tests.Shared.Options;

public sealed class StorageOptionsValidatorTests
{
    private const string Secret = "s3cret-storage-value-never-shown";

    [Theory]
    [InlineData("http://127.0.0.1:5100/s3")]
    [InlineData("http://127.0.0.1:5100/s3/")]
    [InlineData("http://127.0.0.2:5100/s3")]
    [InlineData("http://localhost:5100/s3")]
    [InlineData("http://[::1]:5100/s3")]
    [InlineData("https://storage.example.org/s3")]
    [InlineData("https://storage.example.org")]
    public void Accepts_a_valid_url(string url)
    {
        var result = new StorageOptionsValidator().Validate(null, Options(url: url));

        Assert.True(result.Succeeded, result.FailureMessage);
    }

    [Theory]
    [InlineData("storage.internal", "storage.internal")]
    [InlineData("/storage-path", "/storage-path")]
    [InlineData("ftp://storage.internal/s3", "storage.internal")]
    [InlineData("http://storage.internal/s3", "storage.internal")]
    [InlineData("http://localhost.storage.test/s3", "localhost.storage.test")]
    [InlineData("https://key:hunter2@storage.internal/s3", "hunter2")]
    [InlineData("https://storage.internal/s3?debug=1", "debug")]
    [InlineData("https://storage.internal/s3#top", "#top")]
    public void Refuses_a_malformed_url_naming_the_setting_and_not_the_value(string url, string revealing)
    {
        var result = new StorageOptionsValidator().Validate(null, Options(url: url));

        Assert.True(result.Failed);
        var failure = Assert.Single(result.Failures!);
        Assert.Contains("MINIOASIS_STORAGE_URL", failure, StringComparison.Ordinal);
        Assert.DoesNotContain(revealing, failure, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "MINIOASIS_STORAGE_URL")]
    [InlineData(" ", "MINIOASIS_STORAGE_URL")]
    public void Refuses_a_missing_url(string? url, string setting)
    {
        var result = new StorageOptionsValidator().Validate(null, Options(url: url));

        Assert.Contains(setting, Assert.Single(result.Failures!), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\t")]
    public void Refuses_a_missing_or_blank_key_pair_naming_each_setting(string? value)
    {
        var result = new StorageOptionsValidator().Validate(
            null,
            new StorageOptions { Url = "http://127.0.0.1:5100/s3", AccessKeyId = value, SecretAccessKey = value });

        Assert.Equal(2, result.Failures!.Count());
        Assert.Contains(result.Failures!, failure => failure.Contains("MINIOASIS_STORAGE_ACCESS_KEY_ID", StringComparison.Ordinal));
        Assert.Contains(result.Failures!, failure => failure.Contains("MINIOASIS_STORAGE_SECRET_ACCESS_KEY", StringComparison.Ordinal));
    }

    [Fact]
    public void Never_names_the_secret_in_a_failure()
    {
        var result = new StorageOptionsValidator().Validate(null, Options(url: "http://storage.internal/s3"));

        Assert.DoesNotContain(Secret, result.FailureMessage, StringComparison.Ordinal);
    }

    private static StorageOptions Options(string? url) =>
        new()
        {
            Url = url,
            AccessKeyId = "key-id",
            SecretAccessKey = Secret
        };
}
