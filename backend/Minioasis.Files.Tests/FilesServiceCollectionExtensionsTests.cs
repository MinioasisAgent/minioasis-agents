using Amazon.S3;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Images;
using Minioasis.Application.Titles.Models;
using Minioasis.Files.Portraits.Adapters;
using Minioasis.Files.Shared.Options;
using Minioasis.Files.TitleCovers.Adapters;
using Xunit;

namespace Minioasis.Files.Tests;

public sealed class FilesServiceCollectionExtensionsTests
{
    [Fact]
    public void Resolves_the_s3_adapter_as_the_one_cover_storage_gateway()
    {
        using var services = BuildServices(ValidSettings());

        var gateway = services.GetRequiredService<IImageStorageGateway<TitleId>>();

        Assert.IsType<S3BooksCoverStorageAdapter>(gateway);
        Assert.Same(gateway, services.GetRequiredService<IImageStorageGateway<TitleId>>());
    }

    [Fact]
    public void Resolves_the_s3_adapter_as_the_one_portrait_storage_gateway()
    {
        using var services = BuildServices(ValidSettings());

        var gateway = services.GetRequiredService<IImageStorageGateway<PatronId>>();

        Assert.IsType<S3PortraitStorageAdapter>(gateway);
        Assert.Same(gateway, services.GetRequiredService<IImageStorageGateway<PatronId>>());
    }

    [Fact]
    public void Registers_one_s3_client_for_the_application()
    {
        using var services = BuildServices(ValidSettings());

        var client = services.GetRequiredService<IAmazonS3>();

        Assert.IsType<AmazonS3Client>(client);
        Assert.Same(client, services.GetRequiredService<IAmazonS3>());
    }

    [Fact]
    public void Reads_the_three_settings()
    {
        using var services = BuildServices(ValidSettings());

        var options = services.GetRequiredService<IOptions<StorageOptions>>().Value;

        Assert.Equal("http://127.0.0.1:5100/s3", options.Url);
        Assert.Equal("key-id", options.AccessKeyId);
        Assert.Equal("secret", options.SecretAccessKey);
    }

    [Fact]
    public void Refuses_invalid_settings_when_the_options_are_read()
    {
        var settings = ValidSettings();
        settings["MINIOASIS_STORAGE_URL"] = "http://storage.internal/s3";
        using var services = BuildServices(settings);

        var exception = Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<IOptions<StorageOptions>>().Value);

        Assert.Contains("MINIOASIS_STORAGE_URL", exception.Message, StringComparison.Ordinal);
    }

    private static Dictionary<string, string?> ValidSettings() => new()
    {
        ["MINIOASIS_STORAGE_URL"] = "http://127.0.0.1:5100/s3",
        ["MINIOASIS_STORAGE_ACCESS_KEY_ID"] = "key-id",
        ["MINIOASIS_STORAGE_SECRET_ACCESS_KEY"] = "secret",
    };

    private static ServiceProvider BuildServices(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new ServiceCollection().AddLogging().AddFileStorage(configuration).BuildServiceProvider();
    }
}
