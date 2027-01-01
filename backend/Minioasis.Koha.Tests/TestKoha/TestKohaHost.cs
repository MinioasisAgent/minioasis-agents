using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application;
using Minioasis.Application.Items.Abstractions;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Images;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Authentication.Providers;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using Minioasis.Koha.Tests.Shared.TestDoubles;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The Koha integration as Api registers it, pointed at the test Koha, with the Cloudflare Access headers added
/// and every exchange recorded. The cover storage, which removing a title also calls, is a stand-in that holds nothing.
/// </summary>
internal sealed class TestKohaHost : IDisposable
{
    /// <summary>
    /// The library of the test Koha's service account, which the checks of brief 001 also use for their items.
    /// </summary>
    public const string LibraryId = "TEST";

    /// <summary>The multiple of a lost book's price in these checks, as <c>MINIOASIS_LOST_BOOK_PRICE_MULTIPLE</c> names it in Api.</summary>
    public const string LostBookPriceMultiple = "2";

    /// <summary>The library's time zone in these checks, as <c>MINIOASIS_TIME_ZONE</c> names it in Api.</summary>
    public static readonly TimeZoneInfo LibraryTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kuala_Lumpur");

    /// <summary>Today in <see cref="LibraryTimeZone"/>, as the use cases read it.</summary>
    public static DateOnly Today =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, LibraryTimeZone).DateTime);

    private readonly ServiceProvider services;

    public TestKohaHost(TestKohaSettings settings, string? clientSecret = null, TokenRewritingHandler? rewriting = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [KohaOptions.BaseUrlSetting] = settings.BaseUrl,
                [KohaOptions.ClientIdSetting] = settings.ClientId,
                [KohaOptions.ClientSecretSetting] = clientSecret ?? settings.ClientSecret,
                [KohaOptions.LibraryIdSetting] = LibraryId,
            })
            .Build();

        var collection = new ServiceCollection();
        collection.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(Logs));
        collection.AddApplication();
        collection.AddSingleton(provider => new LibraryCalendar(provider.GetRequiredService<TimeProvider>(), LibraryTimeZone));
        collection.AddSingleton(LostBookCharge.TryCreate(LostBookPriceMultiple, out var lostCharge) ? lostCharge : throw new InvalidOperationException());
        collection.AddKohaIntegration(configuration);
        collection.AddSingleton<IImageStorageGateway<TitleId>, TestKohaCoverStorage>();

        // The factory builds the chain of handlers again after two minutes, and the recording handlers cannot be used in a
        // second chain, so a check that runs longer keeps the first one.
        var oauth = collection.AddHttpClient(KohaClientNames.OAuth)
            .SetHandlerLifetime(Timeout.InfiniteTimeSpan)
            .AddHttpMessageHandler(() => OAuth);
        if (rewriting is not null)
        {
            oauth.AddHttpMessageHandler(() => rewriting);
        }

        oauth.AddHttpMessageHandler(() => new CloudflareAccessHandler(settings));
        collection.AddHttpClient(KohaClientNames.Api)
            .SetHandlerLifetime(Timeout.InfiniteTimeSpan)
            .AddHttpMessageHandler(() => Api)
            .AddHttpMessageHandler(() => new CloudflareAccessHandler(settings));

        services = collection.BuildServiceProvider(validateScopes: true);
        services.GetRequiredService<IStartupValidator>().Validate();
    }

    public RecordingHandler OAuth { get; } = new();

    public RecordingHandler Api { get; } = new();

    public CapturingLoggerProvider Logs { get; } = new();

    public KohaAccessTokenProvider Tokens => services.GetRequiredService<KohaAccessTokenProvider>();

    public IGetItemGateway CreateGateway() => services.CreateScope().ServiceProvider.GetRequiredService<IGetItemGateway>();

    /// <summary>Resolves a use case or a gateway from a new scope, as a request of Api would.</summary>
    public T Resolve<T>()
        where T : notnull => services.CreateScope().ServiceProvider.GetRequiredService<T>();

    /// <summary>
    /// Creates a use case from a new scope as <see cref="Resolve{T}"/> does, but with <paramref name="arguments"/> in
    /// place of the registered services of their types, such as a clock that a check moves forward.
    /// </summary>
    public T Create<T>(params object[] arguments)
        where T : notnull => ActivatorUtilities.CreateInstance<T>(services.CreateScope().ServiceProvider, arguments);

    /// <summary>An HTTP client for set-up and clean-up calls, with the application's handlers and the test's.</summary>
    public HttpClient CreateApiClient()
    {
        var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(KohaClientNames.Api);
        client.BaseAddress = services.GetRequiredService<IOptions<KohaOptions>>().Value.ApiBaseAddress;
        return client;
    }

    public void Dispose() => services.Dispose();
}
