using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Images;
using Minioasis.Application.Titles.Models;
using Minioasis.Files.Covers.Adapters;
using Minioasis.Files.Portraits.Adapters;
using Minioasis.Files.Shared.Clients;
using Minioasis.Files.Shared.Options;

namespace Minioasis.Files;

public static class FilesServiceCollectionExtensions
{
    /// <summary>
    /// Registers the connection to the file storage and the two gateways that use it, for covers and for portraits
    /// (AR-005). The settings are read from <paramref name="configuration"/> when the options are first needed, and
    /// checked when the host starts. Each gateway is one instance for the application, because its S3 client is safe to
    /// share and holds the connections.
    /// </summary>
    public static IServiceCollection AddFileStorage(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<StorageOptions>()
            .Configure(options =>
            {
                options.Url = configuration[StorageOptions.UrlSetting];
                options.AccessKeyId = configuration[StorageOptions.AccessKeyIdSetting];
                options.SecretAccessKey = configuration[StorageOptions.SecretAccessKeySetting];
            })
            .ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<StorageOptions>, StorageOptionsValidator>());

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IImageStorageGateway<TitleId>>(provider => new S3CoverStorageAdapter(
            StorageClientFactory.Create(provider.GetRequiredService<IOptions<StorageOptions>>().Value),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<S3CoverStorageAdapter>>()));
        services.AddSingleton<IImageStorageGateway<PatronId>>(provider => new S3PortraitStorageAdapter(
            StorageClientFactory.Create(provider.GetRequiredService<IOptions<StorageOptions>>().Value),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<S3PortraitStorageAdapter>>()));
        return services;
    }
}
