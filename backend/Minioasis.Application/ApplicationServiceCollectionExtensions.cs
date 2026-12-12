using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Minioasis.Application.Covers.UseCases;
using Minioasis.Application.Items.UseCases;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Members.UseCases;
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
        services.AddScoped<IAddMemberUseCase, AddMemberUseCase>();
        services.AddScoped<IGetMemberUseCase, GetMemberUseCase>();
        services.AddScoped<IUpdateMemberUseCase, UpdateMemberUseCase>();
        services.AddScoped<ISearchMembersUseCase, SearchMembersUseCase>();
        services.AddScoped<IListMemberTypesUseCase, ListMemberTypesUseCase>();
        services.AddScoped<IListMemberGroupsUseCase, ListMemberGroupsUseCase>();
        services.AddScoped<IAddMemberTypeUseCase, AddMemberTypeUseCase>();
        services.AddScoped<ISetMemberTypeLimitsUseCase, SetMemberTypeLimitsUseCase>();
        services.AddScoped<ILendBookUseCase, LendBookUseCase>();
        services.AddScoped<IListMemberLoansUseCase, ListMemberLoansUseCase>();
        services.AddScoped<IStoreTitleCoverUseCase, StoreTitleCoverUseCase>();
        services.AddScoped<IGetTitleCoverUseCase, GetTitleCoverUseCase>();
        services.AddScoped<IDeleteTitleCoverUseCase, DeleteTitleCoverUseCase>();
        services.AddScoped<IReturnBookUseCase, ReturnBookUseCase>();
        services.AddScoped<IListRecentReturnsUseCase, ListRecentReturnsUseCase>();
        services.AddScoped<IListMaterialTypesUseCase, ListMaterialTypesUseCase>();
        services.AddScoped<IListLanguagesUseCase, ListLanguagesUseCase>();
        services.AddScoped<IAddTitleUseCase, AddTitleUseCase>();
        services.AddScoped<IListRecentTitlesUseCase, ListRecentTitlesUseCase>();
        services.AddScoped<IGetTitleUseCase, GetTitleUseCase>();
        services.AddScoped<IAddCopyUseCase, AddCopyUseCase>();
        services.AddScoped<IUpdateTitleUseCase, UpdateTitleUseCase>();
        services.AddScoped<IDeleteTitleUseCase, DeleteTitleUseCase>();
        services.AddScoped<IUpdateCopyUseCase, UpdateCopyUseCase>();
        services.AddScoped<IDeleteCopyUseCase, DeleteCopyUseCase>();
        return services;
    }
}
