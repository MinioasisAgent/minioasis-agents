using Microsoft.Extensions.DependencyInjection;
using Minioasis.Application.CatalogueLists.UseCases;
using Minioasis.Application.Covers.UseCases;
using Minioasis.Application.Items.UseCases;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Portraits.UseCases;
using Minioasis.Application.Renewals.UseCases;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests;

/// <summary>
/// Application references only the abstractions of dependency injection, so these tests read the registrations.
/// Resolving them from the real host is tested in Minioasis.Api.Tests.
/// </summary>
public sealed class ApplicationServiceCollectionExtensionsTests
{
    [Fact]
    public void Registers_the_get_item_use_case_per_request()
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, service => service.ServiceType == typeof(IGetItemUseCase));
        Assert.Equal(typeof(GetItemUseCase), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(IAddPatronUseCase), typeof(AddPatronUseCase))]
    [InlineData(typeof(IGetPatronUseCase), typeof(GetPatronUseCase))]
    [InlineData(typeof(IUpdatePatronUseCase), typeof(UpdatePatronUseCase))]
    [InlineData(typeof(IListPatronTypesUseCase), typeof(ListPatronTypesUseCase))]
    [InlineData(typeof(IAddPatronTypeUseCase), typeof(AddPatronTypeUseCase))]
    [InlineData(typeof(ISetPatronTypeLimitsUseCase), typeof(SetPatronTypeLimitsUseCase))]
    public void Registers_each_patron_use_case_per_request(Type service, Type implementation)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == service);
        Assert.Equal(implementation, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(ICheckOutBookUseCase), typeof(CheckOutBookUseCase))]
    [InlineData(typeof(IListPatronLoansUseCase), typeof(ListPatronLoansUseCase))]
    [InlineData(typeof(IRenewLoanUseCase), typeof(RenewLoanUseCase))]
    [InlineData(typeof(IRenewLoanByBarcodeUseCase), typeof(RenewLoanUseCase))]
    [InlineData(typeof(IReturnBookUseCase), typeof(ReturnBookUseCase))]
    [InlineData(typeof(IListRecentReturnsUseCase), typeof(ListRecentReturnsUseCase))]
    public void Registers_each_loan_renewal_and_return_use_case_per_request(Type service, Type implementation)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == service);
        Assert.Equal(implementation, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(ISearchCatalogueListUseCase), typeof(SearchCatalogueListUseCase))]
    [InlineData(typeof(IAddCatalogueEntryUseCase), typeof(AddCatalogueEntryUseCase))]
    [InlineData(typeof(IRenameCatalogueEntryUseCase), typeof(RenameCatalogueEntryUseCase))]
    [InlineData(typeof(IDeleteCatalogueEntryUseCase), typeof(DeleteCatalogueEntryUseCase))]
    public void Registers_each_catalogue_list_use_case_per_request(Type service, Type implementation)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == service);
        Assert.Equal(implementation, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(IListPatronReservationsUseCase), typeof(ListPatronReservationsUseCase))]
    [InlineData(typeof(IPlaceReservationUseCase), typeof(PlaceReservationUseCase))]
    [InlineData(typeof(ICancelReservationUseCase), typeof(CancelReservationUseCase))]
    [InlineData(typeof(IListReadyReservationsUseCase), typeof(ListReadyReservationsUseCase))]
    public void Registers_each_reservation_use_case_per_request(Type service, Type implementation)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == service);
        Assert.Equal(implementation, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(IStoreTitleCoverUseCase), typeof(StoreTitleCoverUseCase))]
    [InlineData(typeof(IGetTitleCoverUseCase), typeof(GetTitleCoverUseCase))]
    [InlineData(typeof(IDeleteTitleCoverUseCase), typeof(DeleteTitleCoverUseCase))]
    public void Registers_each_cover_use_case_per_request(Type service, Type implementation)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == service);
        Assert.Equal(implementation, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(IStorePatronPortraitUseCase), typeof(StorePatronPortraitUseCase))]
    [InlineData(typeof(IGetPatronPortraitUseCase), typeof(GetPatronPortraitUseCase))]
    [InlineData(typeof(IDeletePatronPortraitUseCase), typeof(DeletePatronPortraitUseCase))]
    public void Registers_each_portrait_use_case_per_request(Type service, Type implementation)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == service);
        Assert.Equal(implementation, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(IListMaterialTypesUseCase), typeof(ListMaterialTypesUseCase))]
    [InlineData(typeof(IListLanguagesUseCase), typeof(ListLanguagesUseCase))]
    [InlineData(typeof(IAddTitleUseCase), typeof(AddTitleUseCase))]
    [InlineData(typeof(ISearchTitlesUseCase), typeof(SearchTitlesUseCase))]
    [InlineData(typeof(IGetTitleUseCase), typeof(GetTitleUseCase))]
    [InlineData(typeof(IAddCopyUseCase), typeof(AddCopyUseCase))]
    [InlineData(typeof(IUpdateTitleUseCase), typeof(UpdateTitleUseCase))]
    [InlineData(typeof(IDeleteTitleUseCase), typeof(DeleteTitleUseCase))]
    [InlineData(typeof(IUpdateCopyUseCase), typeof(UpdateCopyUseCase))]
    [InlineData(typeof(IDeleteCopyUseCase), typeof(DeleteCopyUseCase))]
    public void Registers_each_title_use_case_per_request(Type service, Type implementation)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == service);
        Assert.Equal(implementation, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Fact]
    public void Registers_the_system_clock_unless_a_clock_is_registered()
    {
        var plain = new ServiceCollection().AddApplication();
        var withClock = new ServiceCollection().AddSingleton<TimeProvider>(new Loans.TestDoubles.FixedTimeProvider(DateTimeOffset.UnixEpoch)).AddApplication();

        Assert.Same(TimeProvider.System, Assert.Single(plain, service => service.ServiceType == typeof(TimeProvider)).ImplementationInstance);
        Assert.IsType<Loans.TestDoubles.FixedTimeProvider>(Assert.Single(withClock, service => service.ServiceType == typeof(TimeProvider)).ImplementationInstance);
    }

    [Fact]
    public void Registers_the_default_error_registry_once()
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, service => service.ServiceType == typeof(ApplicationErrorRegistry));
        Assert.Same(ApplicationErrorRegistry.Default, descriptor.ImplementationInstance);
    }
}
