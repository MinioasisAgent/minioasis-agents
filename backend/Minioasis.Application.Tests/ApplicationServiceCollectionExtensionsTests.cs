using Microsoft.Extensions.DependencyInjection;
using Minioasis.Application.CatalogueLists.UseCases;
using Minioasis.Application.Covers.UseCases;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.History.UseCases;
using Minioasis.Application.Items.UseCases;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.LostLoans.UseCases;
using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Adapters;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Portraits.UseCases;
using Minioasis.Application.Renewals.UseCases;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Tests.Shared.TestDoubles;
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

        var descriptor = Assert.Single(services, service => service.ServiceType == typeof(GetItemUseCase));
        Assert.Equal(typeof(GetItemUseCase), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(AddPatronUseCase))]
    [InlineData(typeof(GetPatronUseCase))]
    [InlineData(typeof(UpdatePatronUseCase))]
    [InlineData(typeof(ListPatronTypesUseCase))]
    [InlineData(typeof(AddPatronTypeUseCase))]
    [InlineData(typeof(SetPatronTypeLimitsUseCase))]
    [InlineData(typeof(TerminatePatronUseCase))]
    [InlineData(typeof(SearchPatronsUseCase))]
    public void Registers_each_patron_use_case_per_request(Type useCase)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == useCase);
        Assert.Equal(useCase, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(CheckOutBookUseCase))]
    [InlineData(typeof(ListPatronLoansUseCase))]
    [InlineData(typeof(RenewLoanUseCase))]
    [InlineData(typeof(RenewLoanByBarcodeUseCase))]
    [InlineData(typeof(MarkLoanLostUseCase))]
    [InlineData(typeof(ReturnBookUseCase))]
    [InlineData(typeof(ListRecentReturnsUseCase))]
    public void Registers_each_loan_renewal_and_return_use_case_per_request(Type useCase)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == useCase);
        Assert.Equal(useCase, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(SearchCatalogueListUseCase))]
    [InlineData(typeof(AddCatalogueEntryUseCase))]
    [InlineData(typeof(RenameCatalogueEntryUseCase))]
    [InlineData(typeof(DeleteCatalogueEntryUseCase))]
    public void Registers_each_catalogue_list_use_case_per_request(Type useCase)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == useCase);
        Assert.Equal(useCase, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(ListPatronReservationsUseCase))]
    [InlineData(typeof(PlaceReservationUseCase))]
    [InlineData(typeof(CancelReservationUseCase))]
    [InlineData(typeof(ListReadyReservationsUseCase))]
    [InlineData(typeof(ListReservationsToFetchUseCase))]
    [InlineData(typeof(SetAsideCopyUseCase))]
    public void Registers_each_reservation_use_case_per_request(Type useCase)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == useCase);
        Assert.Equal(useCase, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(StoreTitleCoverUseCase))]
    [InlineData(typeof(GetTitleCoverUseCase))]
    [InlineData(typeof(DeleteTitleCoverUseCase))]
    public void Registers_each_cover_use_case_per_request(Type useCase)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == useCase);
        Assert.Equal(useCase, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(StorePatronPortraitUseCase))]
    [InlineData(typeof(GetPatronPortraitUseCase))]
    [InlineData(typeof(DeletePatronPortraitUseCase))]
    public void Registers_each_portrait_use_case_per_request(Type useCase)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == useCase);
        Assert.Equal(useCase, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(ListMaterialTypesUseCase))]
    [InlineData(typeof(ListLanguagesUseCase))]
    [InlineData(typeof(AddTitleUseCase))]
    [InlineData(typeof(SearchTitlesUseCase))]
    [InlineData(typeof(CountTitlesUseCase))]
    [InlineData(typeof(FindTitleByBarcodeUseCase))]
    [InlineData(typeof(GetTitleUseCase))]
    [InlineData(typeof(AddCopyUseCase))]
    [InlineData(typeof(UpdateTitleUseCase))]
    [InlineData(typeof(DeleteTitleUseCase))]
    [InlineData(typeof(UpdateCopyUseCase))]
    [InlineData(typeof(DeleteCopyUseCase))]
    [InlineData(typeof(MarkCopyLostUseCase))]
    [InlineData(typeof(MarkCopyFoundUseCase))]
    [InlineData(typeof(MarkCopyRepairedUseCase))]
    [InlineData(typeof(WithdrawCopyUseCase))]
    [InlineData(typeof(PutBackCopyUseCase))]
    public void Registers_each_title_use_case_per_request(Type useCase)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == useCase);
        Assert.Equal(useCase, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(GetPatronFinesUseCase))]
    [InlineData(typeof(ListPatronChargesUseCase))]
    [InlineData(typeof(ListPatronCreditsUseCase))]
    [InlineData(typeof(PayFinesUseCase))]
    [InlineData(typeof(WaiveChargeUseCase))]
    [InlineData(typeof(SettleDepositUseCase))]
    [InlineData(typeof(FinishDepositUseCase))]
    public void Registers_each_fines_use_case_per_request(Type useCase)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == useCase);
        Assert.Equal(useCase, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(ListUpgradeOptionsUseCase))]
    [InlineData(typeof(UpgradeMembershipUseCase))]
    [InlineData(typeof(ListRenewalOptionsUseCase))]
    [InlineData(typeof(RenewMembershipUseCase))]
    public void Registers_each_membership_use_case_per_request(Type useCase)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == useCase);
        Assert.Equal(useCase, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Fact]
    public void Registers_the_history_use_case_per_request()
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, service => service.ServiceType == typeof(SearchHistoryUseCase));
        Assert.Equal(typeof(SearchHistoryUseCase), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Theory]
    [InlineData(typeof(PatronStanding))]
    [InlineData(typeof(LoanRenewal))]
    [InlineData(typeof(CopyLostStatusChange))]
    [InlineData(typeof(CopyWithdrawnStatusChange))]
    [InlineData(typeof(FinesPatronReader))]
    [InlineData(typeof(LostLoanReader))]
    [InlineData(typeof(MembershipReader))]
    [InlineData(typeof(MembershipSettlement))]
    [InlineData(typeof(DepositReader))]
    [InlineData(typeof(DepositWithdrawal))]
    public void Registers_each_step_that_use_cases_share_per_request(Type step)
    {
        var services = new ServiceCollection().AddApplication();

        var descriptor = Assert.Single(services, registered => registered.ServiceType == step);
        Assert.Equal(step, descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
    }

    [Fact]
    public void Registers_every_use_case_class_as_itself_per_request_and_nothing_as_a_use_case_interface()
    {
        var services = new ServiceCollection().AddApplication();
        var useCases = typeof(ApplicationServiceCollectionExtensions).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.GetInterfaces().Any(IsUseCaseInterface))
            .ToList();

        Assert.NotEmpty(useCases);
        Assert.All(useCases, useCase =>
        {
            var descriptor = Assert.Single(services, registered => registered.ServiceType == useCase);
            Assert.Equal(useCase, descriptor.ImplementationType);
            Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
        });
        Assert.DoesNotContain(services, registered => IsUseCaseInterface(registered.ServiceType));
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
    public void Registers_the_notification_port_that_sends_nothing_unless_another_is_registered()
    {
        var plain = new ServiceCollection().AddApplication();
        var withBot = new ServiceCollection().AddSingleton<IPatronNoticeGateway>(new RecordingPatronNoticeGateway()).AddApplication();

        var descriptor = Assert.Single(plain, service => service.ServiceType == typeof(IPatronNoticeGateway));
        Assert.Equal((typeof(SilentPatronNoticeAdapter), ServiceLifetime.Singleton), (descriptor.ImplementationType, descriptor.Lifetime));
        Assert.IsType<RecordingPatronNoticeGateway>(Assert.Single(withBot, service => service.ServiceType == typeof(IPatronNoticeGateway)).ImplementationInstance);
    }

    private static bool IsUseCaseInterface(Type type) =>
        type.IsGenericType
        && (type.GetGenericTypeDefinition() == typeof(IUseCase<,>)
            || type.GetGenericTypeDefinition() == typeof(IUseCase<>));
}
