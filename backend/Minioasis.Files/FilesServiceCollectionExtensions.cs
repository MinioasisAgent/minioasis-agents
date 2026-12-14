using Amazon.S3;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Images;
using Minioasis.Application.Titles.Models;
using Minioasis.Files.Portraits.Adapters;
using Minioasis.Files.Shared.Clients;
using Minioasis.Files.Shared.Options;
using Minioasis.Files.TitleCovers.Adapters;

namespace Minioasis.Files;

public static class FilesServiceCollectionExtensions
{
    /// <summary>
    /// Registers the connection to the file storage and the two gateways that use it, for covers and for portraits
    /// (AR-005). The settings are read from <paramref name="configuration"/> when the options are first needed, and
    /// checked when the host starts. The application has one S3 client, which both gateways share, because the client is
    /// safe to share and holds the connections. The container disposes of the client when the application stops.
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

        services.AddSingleton<IAmazonS3>(provider => StorageClientFactory.Create(provider.GetRequiredService<IOptions<StorageOptions>>().Value));
        services.AddSingleton<IImageStorageGateway<TitleId>, S3BooksCoverStorageAdapter>();
        services.AddSingleton<IImageStorageGateway<PatronId>, S3PortraitStorageAdapter>();

        return services;
    }
}
