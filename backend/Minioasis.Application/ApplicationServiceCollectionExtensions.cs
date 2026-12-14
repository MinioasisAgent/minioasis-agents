using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Application.CatalogueLists.UseCases;
using Minioasis.Application.Covers.UseCases;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.History.UseCases;
using Minioasis.Application.Items.UseCases;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Portraits.UseCases;
using Minioasis.Application.Renewals.UseCases;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.UseCases;

namespace Minioasis.Application;

public static class ApplicationServiceCollectionExtensions
{
    /// <summary>
    /// Registers the use cases and the error registry (AR-005).
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(ApplicationErrorRegistry.Default); // Discover all errors written in C# (Minioasis.Application)
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IGetItemUseCase, GetItemUseCase>();
        services.AddScoped<IAddPatronUseCase, AddPatronUseCase>();
        services.AddScoped<PatronStanding>();
        services.AddScoped<IGetPatronUseCase, GetPatronUseCase>();
        services.AddScoped<IUpdatePatronUseCase, UpdatePatronUseCase>();
        services.AddScoped<ITerminatePatronUseCase, TerminatePatronUseCase>();
        services.AddScoped<ISearchPatronsUseCase, SearchPatronsUseCase>();
        services.AddScoped<IListPatronTypesUseCase, ListPatronTypesUseCase>();
        services.AddScoped<IAddPatronTypeUseCase, AddPatronTypeUseCase>();
        services.AddScoped<ISetPatronTypeLimitsUseCase, SetPatronTypeLimitsUseCase>();
        services.AddScoped<ICheckOutBookUseCase, CheckOutBookUseCase>();
        services.AddScoped<IListPatronLoansUseCase, ListPatronLoansUseCase>();
        services.AddScoped<IRenewLoanUseCase, RenewLoanUseCase>();
        services.AddScoped<IRenewLoanByBarcodeUseCase, RenewLoanUseCase>();
        services.AddScoped<IStoreTitleCoverUseCase, StoreTitleCoverUseCase>();
        services.AddScoped<IGetTitleCoverUseCase, GetTitleCoverUseCase>();
        services.AddScoped<IDeleteTitleCoverUseCase, DeleteTitleCoverUseCase>();
        services.AddScoped<IStorePatronPortraitUseCase, StorePatronPortraitUseCase>();
        services.AddScoped<IGetPatronPortraitUseCase, GetPatronPortraitUseCase>();
        services.AddScoped<IDeletePatronPortraitUseCase, DeletePatronPortraitUseCase>();
        services.AddScoped<IReturnBookUseCase, ReturnBookUseCase>();
        services.AddScoped<IListRecentReturnsUseCase, ListRecentReturnsUseCase>();
        services.AddScoped<ISearchHistoryUseCase, SearchHistoryUseCase>();
        services.AddScoped<IListMaterialTypesUseCase, ListMaterialTypesUseCase>();
        services.AddScoped<IListLanguagesUseCase, ListLanguagesUseCase>();
        services.AddScoped<IAddTitleUseCase, AddTitleUseCase>();
        services.AddScoped<ISearchTitlesUseCase, SearchTitlesUseCase>();
        services.AddScoped<IGetTitleUseCase, GetTitleUseCase>();
        services.AddScoped<IAddCopyUseCase, AddCopyUseCase>();
        services.AddScoped<IUpdateTitleUseCase, UpdateTitleUseCase>();
        services.AddScoped<IDeleteTitleUseCase, DeleteTitleUseCase>();
        services.AddScoped<IUpdateCopyUseCase, UpdateCopyUseCase>();
        services.AddScoped<IDeleteCopyUseCase, DeleteCopyUseCase>();
        services.AddScoped<IMarkCopyLostUseCase, CopyLostUseCase>();
        services.AddScoped<IMarkCopyFoundUseCase, CopyLostUseCase>();
        services.AddScoped<ISearchCatalogueListUseCase, SearchCatalogueListUseCase>();
        services.AddScoped<IAddCatalogueEntryUseCase, AddCatalogueEntryUseCase>();
        services.AddScoped<IRenameCatalogueEntryUseCase, RenameCatalogueEntryUseCase>();
        services.AddScoped<IDeleteCatalogueEntryUseCase, DeleteCatalogueEntryUseCase>();
        services.AddScoped<FinesPatronReader>();
        services.AddScoped<LateLoanEstimator>();
        services.AddScoped<IGetPatronFinesUseCase, GetPatronFinesUseCase>();
        services.AddScoped<IListPatronChargesUseCase, ListPatronChargesUseCase>();
        services.AddScoped<IListPatronCreditsUseCase, ListPatronCreditsUseCase>();
        services.AddScoped<IPayFinesUseCase, PayFinesUseCase>();
        services.AddScoped<IWaiveChargeUseCase, WaiveChargeUseCase>();
        services.AddScoped<DeferralCleanup>();
        services.AddScoped<IDeferChargeUseCase, ChargeDeferralUseCase>();
        services.AddScoped<IUndeferChargeUseCase, ChargeDeferralUseCase>();
        services.AddScoped<IListPatronReservationsUseCase, ListPatronReservationsUseCase>();
        services.AddScoped<IPlaceReservationUseCase, PlaceReservationUseCase>();
        services.AddScoped<ICancelReservationUseCase, CancelReservationUseCase>();
        services.AddScoped<IListReadyReservationsUseCase, ListReadyReservationsUseCase>();
        services.AddScoped<MembershipReader>();
        services.AddScoped<BookedTypeSwitch>();
        services.AddScoped<IListUpgradeOptionsUseCase, ListUpgradeOptionsUseCase>();
        services.AddScoped<IUpgradeMembershipUseCase, UpgradeMembershipUseCase>();
        services.AddScoped<IListRenewalOptionsUseCase, ListRenewalOptionsUseCase>();
        services.AddScoped<IRenewMembershipUseCase, RenewMembershipUseCase>();
        return services;
    }
}
