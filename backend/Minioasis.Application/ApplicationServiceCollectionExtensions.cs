using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Application.CatalogueLists.UseCases;
using Minioasis.Application.Covers.UseCases;
using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.History.UseCases;
using Minioasis.Application.Items.UseCases;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.LostLoans.UseCases;
using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Money.UseCases;
using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Notices.Adapters;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Portraits.UseCases;
using Minioasis.Application.Renewals.UseCases;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.TelegramLinks.UseCases;
using Minioasis.Application.Titles.UseCases;

namespace Minioasis.Application;

public static class ApplicationServiceCollectionExtensions
{
    /// <summary>
    /// Registers the use cases, each as its concrete class, the steps that use cases share, the clock, and the
    /// notification port's default, which sends nothing until the patrons' Telegram bot replaces it (AR-005; brief 038,
    /// part 3).
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IPatronNoticeGateway, SilentPatronNoticeAdapter>();
        services.AddScoped<GetItemUseCase>();
        services.AddScoped<AddPatronUseCase>();
        services.AddScoped<PatronStanding>();
        services.AddScoped<GetPatronUseCase>();
        services.AddScoped<UpdatePatronUseCase>();
        services.AddScoped<TerminatePatronUseCase>();
        services.AddScoped<SearchPatronsUseCase>();
        services.AddScoped<ListPatronTypesUseCase>();
        services.AddScoped<AddPatronTypeUseCase>();
        services.AddScoped<SetPatronTypeLimitsUseCase>();
        services.AddScoped<CheckOutBookUseCase>();
        services.AddScoped<ListPatronLoansUseCase>();
        services.AddScoped<LoanRenewal>();
        services.AddScoped<RenewLoanUseCase>();
        services.AddScoped<RenewLoanByBarcodeUseCase>();
        services.AddScoped<MarkLoanLostUseCase>();
        services.AddScoped<StoreTitleCoverUseCase>();
        services.AddScoped<GetTitleCoverUseCase>();
        services.AddScoped<DeleteTitleCoverUseCase>();
        services.AddScoped<StorePatronPortraitUseCase>();
        services.AddScoped<GetPatronPortraitUseCase>();
        services.AddScoped<DeletePatronPortraitUseCase>();
        services.AddScoped<ReturnBookUseCase>();
        services.AddScoped<ListRecentReturnsUseCase>();
        services.AddScoped<SearchHistoryUseCase>();
        services.AddScoped<SearchMoneyUseCase>();
        services.AddScoped<SearchDepositsHeldUseCase>();
        services.AddScoped<ListMaterialTypesUseCase>();
        services.AddScoped<ListLanguagesUseCase>();
        services.AddScoped<AddTitleUseCase>();
        services.AddScoped<SearchTitlesUseCase>();
        services.AddScoped<CountTitlesUseCase>();
        services.AddScoped<FindTitleByBarcodeUseCase>();
        services.AddScoped<GetTitleUseCase>();
        services.AddScoped<AddCopyUseCase>();
        services.AddScoped<UpdateTitleUseCase>();
        services.AddScoped<DeleteTitleUseCase>();
        services.AddScoped<UpdateCopyUseCase>();
        services.AddScoped<DeleteCopyUseCase>();
        services.AddScoped<CopyLostStatusChange>();
        services.AddScoped<MarkCopyLostUseCase>();
        services.AddScoped<MarkCopyFoundUseCase>();
        services.AddScoped<MarkCopyRepairedUseCase>();
        services.AddScoped<CopyWithdrawnStatusChange>();
        services.AddScoped<WithdrawCopyUseCase>();
        services.AddScoped<PutBackCopyUseCase>();
        services.AddScoped<SearchCatalogueListUseCase>();
        services.AddScoped<AddCatalogueEntryUseCase>();
        services.AddScoped<RenameCatalogueEntryUseCase>();
        services.AddScoped<DeleteCatalogueEntryUseCase>();
        services.AddScoped<FinesPatronReader>();
        services.AddScoped<LostLoanReader>();
        services.AddScoped<DepositReader>();
        services.AddScoped<DepositWithdrawal>();
        services.AddScoped<SettleDepositUseCase>();
        services.AddScoped<FinishDepositUseCase>();
        services.AddScoped<MembershipSettlement>();
        services.AddScoped<GetPatronFinesUseCase>();
        services.AddScoped<ListPatronChargesUseCase>();
        services.AddScoped<ListPatronCreditsUseCase>();
        services.AddScoped<PayFinesUseCase>();
        services.AddScoped<WaiveChargeUseCase>();
        services.AddScoped<CorrectChargeUseCase>();
        services.AddScoped<CorrectCreditUseCase>();
        services.AddScoped<ListPatronReservationsUseCase>();
        services.AddScoped<PlaceReservationUseCase>();
        services.AddScoped<CancelReservationUseCase>();
        services.AddScoped<ListReadyReservationsUseCase>();
        services.AddScoped<ListTitleReservationsUseCase>();
        services.AddScoped<ListReservationsToFetchUseCase>();
        services.AddScoped<SetAsideCopyUseCase>();
        services.AddScoped<MembershipReader>();
        services.AddScoped<PaidFeeSaving>();
        services.AddScoped<ListUpgradeOptionsUseCase>();
        services.AddScoped<UpgradeMembershipUseCase>();
        services.AddScoped<ListRenewalOptionsUseCase>();
        services.AddScoped<RenewMembershipUseCase>();
        services.AddScoped<SearchTelegramLinksUseCase>();
        services.AddScoped<DeleteTelegramLinkUseCase>();
        return services;
    }
}
