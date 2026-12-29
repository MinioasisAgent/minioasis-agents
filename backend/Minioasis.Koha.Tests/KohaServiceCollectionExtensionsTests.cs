using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.Items.Abstractions;
using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.LostLoans.Abstractions;
using Minioasis.Application.Memberships.Abstractions;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Koha.Authentication.Handlers;
using Minioasis.Koha.Authentication.Providers;
using Minioasis.Koha.CatalogueLists.Adapters;
using Minioasis.Koha.Items.Adapters;
using Minioasis.Koha.Loans.Adapters;
using Minioasis.Koha.LostLoans.Adapters;
using Minioasis.Koha.Memberships.Adapters;
using Minioasis.Koha.Patrons.Adapters;
using Minioasis.Koha.Renewals.Adapters;
using Minioasis.Koha.Reservations.Adapters;
using Minioasis.Koha.Returns.Adapters;
using Minioasis.Koha.Shared.Handlers;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using Minioasis.Koha.Titles.Adapters;
using Xunit;

namespace Minioasis.Koha.Tests;

public sealed class KohaServiceCollectionExtensionsTests
{
    [Fact]
    public void The_api_client_converts_failures_then_applies_the_deadline_the_bearer_token_and_the_charset_correction()
    {
        using var services = BuildServices();

        var chain = HandlerChain(services, KohaClientNames.Api);

        Assert.Equal(
            [typeof(KohaFailureHandler), typeof(KohaDeadlineHandler), typeof(KohaBearerHandler), typeof(KohaCharsetCorrectionHandler)],
            chain.Where(IsKohaHandler).Select(handler => handler.GetType()));
        var primary = Assert.IsType<SocketsHttpHandler>(chain[^1]);
        Assert.False(primary.AllowAutoRedirect);
    }

    [Fact]
    public void The_oauth_client_applies_the_deadline_then_the_charset_correction_with_no_bearer_handler_and_no_redirect()
    {
        using var services = BuildServices();

        var chain = HandlerChain(services, KohaClientNames.OAuth);

        Assert.Equal(
            [typeof(KohaDeadlineHandler), typeof(KohaCharsetCorrectionHandler)],
            chain.Where(IsKohaHandler).Select(handler => handler.GetType()));
        var primary = Assert.IsType<SocketsHttpHandler>(chain[^1]);
        Assert.False(primary.AllowAutoRedirect);
    }

    [Fact]
    public void Only_the_oauth_client_carries_the_basic_credentials()
    {
        using var services = BuildServices();
        var factory = services.GetRequiredService<IHttpClientFactory>();

        using var oauth = factory.CreateClient(KohaClientNames.OAuth);
        using var api = factory.CreateClient(KohaClientNames.Api);

        Assert.Equal("Basic", oauth.DefaultRequestHeaders.Authorization!.Scheme);
        Assert.Null(api.DefaultRequestHeaders.Authorization);
    }

    [Fact]
    public void Resolves_the_get_item_gateway_and_one_shared_token_provider()
    {
        using var services = BuildServices();
        using var scope = services.CreateScope();

        Assert.IsType<KohaGetItemAdapter>(scope.ServiceProvider.GetRequiredService<IGetItemGateway>());
        Assert.Same(
            services.GetRequiredService<KohaAccessTokenProvider>(),
            scope.ServiceProvider.GetRequiredService<KohaAccessTokenProvider>());
        Assert.Same(TimeProvider.System, services.GetRequiredService<TimeProvider>());
    }

    [Fact]
    public void Resolves_the_four_patron_gateways_to_their_koha_adapters()
    {
        using var services = BuildServices();
        using var scope = services.CreateScope();

        Assert.IsType<KohaListPatronCategoriesAdapter>(scope.ServiceProvider.GetRequiredService<IListPatronCategoriesGateway>());
        Assert.IsType<KohaAddPatronAdapter>(scope.ServiceProvider.GetRequiredService<IAddPatronGateway>());
        Assert.IsType<KohaGetPatronAdapter>(scope.ServiceProvider.GetRequiredService<IGetPatronGateway>());
        Assert.IsType<KohaUpdatePatronAdapter>(scope.ServiceProvider.GetRequiredService<IUpdatePatronGateway>());
    }

    [Fact]
    public void Resolves_the_three_patron_type_gateways_to_their_koha_adapters()
    {
        using var services = BuildServices();
        using var scope = services.CreateScope();

        Assert.IsType<KohaAddPatronCategoryAdapter>(scope.ServiceProvider.GetRequiredService<IAddPatronCategoryGateway>());
        Assert.IsType<KohaPatronTypeLimitsAdapter>(scope.ServiceProvider.GetRequiredService<IListPatronTypeLimitsGateway>());
        Assert.IsType<KohaPatronTypeLimitsAdapter>(scope.ServiceProvider.GetRequiredService<ISetPatronTypeLimitsGateway>());
    }

    [Fact]
    public void Resolves_the_four_loan_gateways_to_their_koha_adapters()
    {
        using var services = BuildServices();
        using var scope = services.CreateScope();

        Assert.IsType<KohaCheckOutBookAdapter>(scope.ServiceProvider.GetRequiredService<ICheckOutBookGateway>());
        Assert.IsType<KohaCheckOutBookAdapter>(scope.ServiceProvider.GetRequiredService<ICheckOutAnywayGateway>());
        Assert.IsType<KohaListPatronLoansAdapter>(scope.ServiceProvider.GetRequiredService<IListPatronLoansGateway>());
        Assert.IsType<KohaGetRenewalsAllowedAdapter>(scope.ServiceProvider.GetRequiredService<IGetRenewalsAllowedGateway>());
    }

    [Fact]
    public void Resolves_the_lost_loan_gateway_to_its_koha_adapter()
    {
        using var services = BuildServices();
        using var scope = services.CreateScope();

        Assert.IsType<KohaLostLoanAdapter>(scope.ServiceProvider.GetRequiredService<ILostLoanGateway>());
    }

    [Fact]
    public void Resolves_the_copy_damaged_gateway_to_its_koha_adapter()
    {
        using var services = BuildServices();
        using var scope = services.CreateScope();

        Assert.IsType<KohaCopyDamagedAdapter>(scope.ServiceProvider.GetRequiredService<ICopyDamagedGateway>());
    }

    [Fact]
    public void Resolves_the_two_renewal_gateways_to_their_koha_adapters()
    {
        using var services = BuildServices();
        using var scope = services.CreateScope();

        Assert.IsType<KohaFindItemByBarcodeAdapter>(scope.ServiceProvider.GetRequiredService<IFindItemByBarcodeGateway>());
        Assert.IsType<KohaRenewLoanAdapter>(scope.ServiceProvider.GetRequiredService<IRenewLoanGateway>());
    }

    [Fact]
    public void Resolves_the_two_return_gateways_to_their_koha_adapters()
    {
        using var services = BuildServices();
        using var scope = services.CreateScope();

        Assert.IsType<KohaReturnBookAdapter>(scope.ServiceProvider.GetRequiredService<IReturnBookGateway>());
        Assert.IsType<KohaListRecentReturnsAdapter>(scope.ServiceProvider.GetRequiredService<IListRecentReturnsGateway>());
    }

    [Fact]
    public void Resolves_the_seven_reservation_gateways_to_their_koha_adapters()
    {
        using var services = BuildServices();
        using var scope = services.CreateScope();

        Assert.IsType<KohaListPatronReservationsAdapter>(scope.ServiceProvider.GetRequiredService<IListPatronReservationsGateway>());
        Assert.IsType<KohaPlaceReservationAdapter>(scope.ServiceProvider.GetRequiredService<IPlaceReservationGateway>());
        Assert.IsType<KohaCancelReservationAdapter>(scope.ServiceProvider.GetRequiredService<ICancelReservationGateway>());
        Assert.IsType<KohaListReadyReservationsAdapter>(scope.ServiceProvider.GetRequiredService<IListReadyReservationsGateway>());
        Assert.IsType<KohaTitleShelfAdapter>(scope.ServiceProvider.GetRequiredService<ITitleShelfGateway>());
        Assert.IsType<KohaListReservationsToFetchAdapter>(scope.ServiceProvider.GetRequiredService<IListReservationsToFetchGateway>());
        Assert.IsType<KohaSetAsideCopyAdapter>(scope.ServiceProvider.GetRequiredService<ISetAsideCopyGateway>());
    }

    [Fact]
    public void Resolves_the_patron_mark_gateway_to_its_koha_adapter()
    {
        using var services = BuildServices();
        using var scope = services.CreateScope();

        Assert.IsType<KohaPatronMarkAdapter>(scope.ServiceProvider.GetRequiredService<IPatronMarkGateway>());
    }

    [Fact]
    public void Resolves_the_membership_gateway_to_its_koha_adapter()
    {
        using var services = BuildServices();
        using var scope = services.CreateScope();

        Assert.IsType<KohaMembershipAdapter>(scope.ServiceProvider.GetRequiredService<IMembershipGateway>());
    }

    [Fact]
    public void Resolves_each_catalogue_list_gateway_to_its_koha_adapter_with_one_adapter_per_scope_for_shared_reads()
    {
        using var services = BuildServices();
        using var scope = services.CreateScope();

        var search = Assert.IsType<KohaListVendorsAdapter>(scope.ServiceProvider.GetRequiredService<ISearchCatalogueListGateway>());
        Assert.Same(search, scope.ServiceProvider.GetRequiredService<IFindCatalogueEntryGateway>());
        Assert.IsType<KohaAddCatalogueEntryAdapter>(scope.ServiceProvider.GetRequiredService<IAddCatalogueEntryGateway>());
        var delete = Assert.IsType<KohaDeleteCatalogueEntryAdapter>(scope.ServiceProvider.GetRequiredService<IDeleteCatalogueEntryGateway>());
        Assert.Same(delete, scope.ServiceProvider.GetRequiredService<IReadCatalogueEntryGateway>());
        Assert.IsType<KohaRenameCatalogueEntryAdapter>(scope.ServiceProvider.GetRequiredService<IRenameCatalogueEntryGateway>());
        Assert.IsType<KohaCatalogueEntryUseAdapter>(scope.ServiceProvider.GetRequiredService<IFindCatalogueEntryUseGateway>());
    }

    [Fact]
    public void Resolves_the_twelve_title_gateways_to_their_koha_adapters()
    {
        using var services = BuildServices();
        using var scope = services.CreateScope();

        Assert.IsType<KohaListMaterialTypesAdapter>(scope.ServiceProvider.GetRequiredService<IListMaterialTypesGateway>());
        Assert.IsType<KohaAddTitleAdapter>(scope.ServiceProvider.GetRequiredService<IAddTitleGateway>());
        Assert.IsType<KohaSearchTitlesAdapter>(scope.ServiceProvider.GetRequiredService<ISearchTitlesGateway>());
        Assert.Same(
            scope.ServiceProvider.GetRequiredService<ISearchTitlesGateway>(),
            Assert.IsType<KohaSearchTitlesAdapter>(scope.ServiceProvider.GetRequiredService<ICountTitlesGateway>()));
        Assert.IsType<KohaFindTitleByBarcodeAdapter>(scope.ServiceProvider.GetRequiredService<IFindTitleByBarcodeGateway>());
        Assert.IsType<KohaListReservedCopiesAdapter>(scope.ServiceProvider.GetRequiredService<IListReservedCopiesGateway>());
        Assert.IsType<KohaGetTitleAdapter>(scope.ServiceProvider.GetRequiredService<IGetTitleGateway>());
        Assert.IsType<KohaAddCopyAdapter>(scope.ServiceProvider.GetRequiredService<IAddCopyGateway>());
        Assert.IsType<KohaUpdateTitleAdapter>(scope.ServiceProvider.GetRequiredService<IUpdateTitleGateway>());
        Assert.IsType<KohaDeleteTitleAdapter>(scope.ServiceProvider.GetRequiredService<IDeleteTitleGateway>());
        Assert.IsType<KohaUpdateCopyAdapter>(scope.ServiceProvider.GetRequiredService<IUpdateCopyGateway>());
        Assert.IsType<KohaDeleteCopyAdapter>(scope.ServiceProvider.GetRequiredService<IDeleteCopyGateway>());
    }

    [Fact]
    public void Reads_the_four_settings_from_configuration()
    {
        using var services = BuildServices();

        var options = services.GetRequiredService<IOptions<KohaOptions>>().Value;

        Assert.Equal("https://koha.test", options.BaseUrl);
        Assert.Equal("client", options.ClientId);
        Assert.Equal("secret", options.ClientSecret);
        Assert.Equal("MAIN", options.LibraryId);
    }

    [Fact]
    public void Checks_the_settings_when_the_host_starts()
    {
        using var services = BuildServices(baseUrl: "http://koha.internal");

        var exception = Assert.Throws<OptionsValidationException>(
            () => services.GetRequiredService<IStartupValidator>().Validate());
        Assert.Contains("MINIOASIS_KOHA_BASE_URL", exception.Message, StringComparison.Ordinal);
    }

    private static bool IsKohaHandler(HttpMessageHandler handler) =>
        handler.GetType().Namespace!.StartsWith("Minioasis.Koha", StringComparison.Ordinal);

    private static List<HttpMessageHandler> HandlerChain(IServiceProvider services, string name)
    {
        var chain = new List<HttpMessageHandler>();
        HttpMessageHandler? handler = services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(name);
        while (handler is not null)
        {
            chain.Add(handler);
            handler = (handler as DelegatingHandler)?.InnerHandler;
        }

        return chain;
    }

    private static ServiceProvider BuildServices(string baseUrl = "https://koha.test")
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["MINIOASIS_KOHA_BASE_URL"] = baseUrl,
                ["MINIOASIS_KOHA_CLIENT_ID"] = "client",
                ["MINIOASIS_KOHA_CLIENT_SECRET"] = "secret",
                ["MINIOASIS_KOHA_LIBRARY_ID"] = "MAIN",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddKohaIntegration(configuration);
        return services.BuildServiceProvider(validateScopes: true);
    }
}
