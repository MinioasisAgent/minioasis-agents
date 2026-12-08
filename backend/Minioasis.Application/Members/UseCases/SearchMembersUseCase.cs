using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Members.UseCases;

/// <summary>
/// Finds members by card number, name, IC, or mobile number (brief 006, part 3).
/// </summary>
/// <remarks>
/// The patron categories are read first, because a patron of a category of the category type "Staff" is never
/// returned (rule 3) and the member type name comes from the same list (rule 6). When that read fails, the search is
/// not made, and nothing is returned in part (rule 7).
/// </remarks>
internal sealed class SearchMembersUseCase(
    IListPatronCategoriesGateway categoriesGateway,
    ISearchMembersGateway searchGateway) : ISearchMembersUseCase
{
    /// <summary>The most members that one answer returns (rule 4).</summary>
    public const int MaximumMembers = 50;

    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<MemberSearchResponse>> ExecuteAsync(
        SearchMembersRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Text is null)
        {
            return Failure(MemberErrorDefinitions.InvalidRequest);
        }

        if (!MemberSearch.TryCreate(request.Text, out var search))
        {
            return Failure(MemberErrorDefinitions.InvalidSearch);
        }

        var categories = await categoriesGateway.ListPatronCategoriesAsync(cancellationToken);
        if (!categories.IsListed)
        {
            return Failure(MemberListRules.ErrorOf(categories.Outcome));
        }

        var staffCodes = categories.Entries.Where(category => category.IsStaff).Select(category => category.Code).ToList();
        var result = await searchGateway.SearchMembersAsync(search, staffCodes, MaximumMembers, cancellationToken);
        if (!result.IsListed)
        {
            return Failure(MemberListRules.ErrorOf(result.Outcome));
        }

        var names = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var category in categories.Entries)
        {
            names.TryAdd(category.Code, category.Name);
        }

        return ApplicationResult<MemberSearchResponse>.Success(
            new MemberSearchResponse(result.Total, [.. result.Members.Select(member => ToResponse(member, names))]));
    }

    private static MemberSummaryResponse ToResponse(FoundMember member, Dictionary<string, string?> names) =>
        new(
            member.Id,
            member.CardNumber,
            member.FirstName,
            member.LastName,
            member.ChineseName,
            member.Ic,
            member.Mobile,
            MemberListRules.NameOrCode(names.GetValueOrDefault(member.CategoryCode), member.CategoryCode),
            member.ExpiryDate,
            member.Expired);

    private static ApplicationResult<MemberSearchResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<MemberSearchResponse>.Failure(
            new ApplicationError(definition, MemberOperationNames.Search, NoMetadata));
}
