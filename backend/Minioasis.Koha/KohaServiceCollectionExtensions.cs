using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.History.Abstractions;
using Minioasis.Application.Items.Abstractions;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.LostLoans.Abstractions;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Money.Abstractions;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Koha.Authentication.Handlers;
using Minioasis.Koha.Authentication.Providers;
using Minioasis.Koha.CatalogueLists.Adapters;
using Minioasis.Koha.Fines.Adapters;
using Minioasis.Koha.History.Adapters;
using Minioasis.Koha.Items.Adapters;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.LostLoans.Adapters;
using Minioasis.Koha.Memberships.Adapters;
using Minioasis.Koha.Money.Adapters;
using Minioasis.Koha.Patrons.Adapters;
using Minioasis.Koha.Renewals.Adapters;
using Minioasis.Koha.Reservations.Adapters;
using Minioasis.Koha.Returns.Adapters;
using Minioasis.Koha.Shared.Handlers;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using Minioasis.Koha.Titles.Adapters;
using System.Net.Http.Headers;
using System.Text;

namespace Minioasis.Koha;

public static class KohaServiceCollectionExtensions
{
    /// <summary>
    /// Registers the connection to Koha and the gateways that use it (AR-005). The settings are read from
    /// <paramref name="configuration"/> when the options are first needed, and checked when the host starts.
    /// </summary>
    public static IServiceCollection AddKohaIntegration(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptionsWithValidateOnStart<KohaOptions, KohaOptionsValidator>()
            .Configure(options =>
            {
                options.BaseUrl = configuration[KohaOptions.BaseUrlSetting];
                options.ClientId = configuration[KohaOptions.ClientIdSetting];
                options.ClientSecret = configuration[KohaOptions.ClientSecretSetting];
                options.LibraryId = configuration[KohaOptions.LibraryIdSetting];
            });

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<KohaAccessTokenProvider>();
        services.AddTransient<KohaFailureHandler>();
        services.AddTransient<KohaDeadlineHandler>();
        services.AddTransient<KohaBearerHandler>();
        services.AddTransient<KohaCharsetCorrectionHandler>();

        // The Basic credentials are Base64 of "identifier:secret" in UTF-8, as curl builds them (brief 001, part 4).
        services.AddHttpClient(KohaClientNames.OAuth)
            .ConfigureHttpClient((provider, client) =>
            {
                var options = provider.GetRequiredService<IOptions<KohaOptions>>().Value;
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                    "Basic",
                    Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.ClientId}:{options.ClientSecret}")));
            })
            .ConfigurePrimaryHttpMessageHandler(CreatePrimaryHandler)
            .AddHttpMessageHandler<KohaDeadlineHandler>()
            .AddHttpMessageHandler<KohaCharsetCorrectionHandler>();

        services.AddHttpClient(KohaClientNames.Api)
            .ConfigurePrimaryHttpMessageHandler(CreatePrimaryHandler)
            .AddHttpMessageHandler<KohaFailureHandler>()
            .AddHttpMessageHandler<KohaDeadlineHandler>()
            .AddHttpMessageHandler<KohaBearerHandler>()
            .AddHttpMessageHandler<KohaCharsetCorrectionHandler>();

        services.AddScoped<IGetItemGateway, KohaGetItemAdapter>();
        services.AddScoped<IListPatronCategoriesGateway, KohaListPatronCategoriesAdapter>();
        services.AddScoped<IAddPatronGateway, KohaAddPatronAdapter>();
        services.AddScoped<IGetPatronGateway, KohaGetPatronAdapter>();
        services.AddScoped<IUpdatePatronGateway, KohaUpdatePatronAdapter>();
        services.AddScoped<ISearchPatronsGateway, KohaSearchPatronsAdapter>();
        services.AddScoped<IAddPatronCategoryGateway, KohaAddPatronCategoryAdapter>();
        services.AddScoped<KohaPatronTypeLimitsAdapter>();
        services.AddScoped<IListPatronTypeLimitsGateway>(provider => provider.GetRequiredService<KohaPatronTypeLimitsAdapter>());
        services.AddScoped<ISetPatronTypeLimitsGateway>(provider => provider.GetRequiredService<KohaPatronTypeLimitsAdapter>());
        services.AddScoped<KohaCheckOutBookAdapter>();
        services.AddScoped<ICheckOutBookGateway>(provider => provider.GetRequiredService<KohaCheckOutBookAdapter>());
        services.AddScoped<ICheckOutAnywayGateway>(provider => provider.GetRequiredService<KohaCheckOutBookAdapter>());
        services.AddScoped<IListPatronLoansGateway, KohaListPatronLoansAdapter>();
        services.AddScoped<IGetRenewalsAllowedGateway, KohaGetRenewalsAllowedAdapter>();
        services.AddScoped<IFindItemByBarcodeGateway, KohaFindItemByBarcodeAdapter>();
        services.AddScoped<IRenewLoanGateway, KohaRenewLoanAdapter>();
        services.AddScoped<IReturnBookGateway, KohaReturnBookAdapter>();
        services.AddScoped<IListRecentReturnsGateway, KohaListRecentReturnsAdapter>();
        services.AddScoped<IHistoryGateway, KohaHistoryAdapter>();
        services.AddScoped<IMoneyGateway, KohaMoneyAdapter>();
        services.AddScoped<IListMaterialTypesGateway, KohaListMaterialTypesAdapter>();
        services.AddScoped<IAddTitleGateway, KohaAddTitleAdapter>();
        services.AddScoped<KohaSearchTitlesAdapter>();
        services.AddScoped<ISearchTitlesGateway>(provider => provider.GetRequiredService<KohaSearchTitlesAdapter>());
        services.AddScoped<ICountTitlesGateway>(provider => provider.GetRequiredService<KohaSearchTitlesAdapter>());
        services.AddScoped<IFindTitleByBarcodeGateway, KohaFindTitleByBarcodeAdapter>();
        services.AddScoped<IListReservedCopiesGateway, KohaListReservedCopiesAdapter>();
        services.AddScoped<IGetTitleGateway, KohaGetTitleAdapter>();
        services.AddScoped<IAddCopyGateway, KohaAddCopyAdapter>();
        services.AddScoped<IUpdateTitleGateway, KohaUpdateTitleAdapter>();
        services.AddScoped<IDeleteTitleGateway, KohaDeleteTitleAdapter>();
        services.AddScoped<IUpdateCopyGateway, KohaUpdateCopyAdapter>();
        services.AddScoped<IDeleteCopyGateway, KohaDeleteCopyAdapter>();
        services.AddScoped<ICopyStatusGateway, KohaCopyStatusAdapter>();
        services.AddScoped<ICopyDamagedGateway, KohaCopyDamagedAdapter>();
        services.AddScoped<ILostLoanGateway, KohaLostLoanAdapter>();
        services.AddScoped<KohaListVendorsAdapter>();
        services.AddScoped<ISearchCatalogueListGateway>(provider => provider.GetRequiredService<KohaListVendorsAdapter>());
        services.AddScoped<IFindCatalogueEntryGateway>(provider => provider.GetRequiredService<KohaListVendorsAdapter>());
        services.AddScoped<IReadCatalogueEntriesGateway>(provider => provider.GetRequiredService<KohaListVendorsAdapter>());
        services.AddScoped<IAddCatalogueEntryGateway, KohaAddCatalogueEntryAdapter>();
        services.AddScoped<KohaDeleteCatalogueEntryAdapter>();
        services.AddScoped<IReadCatalogueEntryGateway>(provider => provider.GetRequiredService<KohaDeleteCatalogueEntryAdapter>());
        services.AddScoped<IDeleteCatalogueEntryGateway>(provider => provider.GetRequiredService<KohaDeleteCatalogueEntryAdapter>());
        services.AddScoped<IRenameCatalogueEntryGateway, KohaRenameCatalogueEntryAdapter>();
        services.AddScoped<IFindCatalogueEntryUseGateway, KohaCatalogueEntryUseAdapter>();
        services.AddScoped<IPatronAccountGateway, KohaPatronAccountAdapter>();
        services.AddScoped<IListPatronReservationsGateway, KohaListPatronReservationsAdapter>();
        services.AddScoped<ITitleShelfGateway, KohaTitleShelfAdapter>();
        services.AddScoped<IPlaceReservationGateway, KohaPlaceReservationAdapter>();
        services.AddScoped<IListReservationsToFetchGateway, KohaListReservationsToFetchAdapter>();
        services.AddScoped<ISetAsideCopyGateway, KohaSetAsideCopyAdapter>();
        services.AddScoped<ICancelReservationGateway, KohaCancelReservationAdapter>();
        services.AddScoped<IListReadyReservationsGateway, KohaListReadyReservationsAdapter>();
        services.AddScoped<IMembershipGateway, KohaMembershipAdapter>();
        services.AddScoped<IPatronMarkGateway, KohaPatronMarkAdapter>();
        return services;
    }

    /// <summary>
    /// Redirects are not followed: a redirect means that the base URL is wrong, and following it would hide that.
    /// </summary>
    private static SocketsHttpHandler CreatePrimaryHandler() => new() { AllowAutoRedirect = false };
}
