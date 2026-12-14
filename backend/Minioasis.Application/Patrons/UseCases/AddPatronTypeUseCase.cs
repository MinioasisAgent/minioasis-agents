using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Policies;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Adds a patron type (brief 004, part 3): checks every field, reads Koha's patron categories, refuses a name that a
/// patron type already has, derives the code, creates the patron category, and sets its circulation rules.
/// </summary>
/// <remarks>
/// The answer holds the values of the request, not of Koha's answers. When the rules fail after the create, the
/// category stays in Koha without rules of its own, and the client gets the failure (brief 004, part 8).
/// </remarks>
public sealed class AddPatronTypeUseCase(
    IListPatronCategoriesGateway categories,
    IAddPatronCategoryGateway patronCategories,
    ISetPatronTypeLimitsGateway limits,
    LibraryCalendar calendar) : IUseCase<AddPatronTypeRequest, PatronTypeResponse>
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<PatronTypeResponse>> ExecuteAsync(
        AddPatronTypeRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!NewPatronType.TryCreate(request, out var patronType, out var invalidField))
        {
            return Failure(PatronTypeRules.ErrorOf(invalidField));
        }

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        if (!categoryList.IsListed)
        {
            return Failure(ListRules.ErrorOf(categoryList.Outcome));
        }

        var patronTypeNames = PatronListRules.PatronTypes(categoryList.Entries)
            .Select(category => ListRules.NameOrCode(category.Name, category.Code));
        if (PatronTypeNamePolicy.IsTaken(patronType.Name, patronTypeNames))
        {
            return Failure(PatronTypeErrorDefinitions.NameTaken);
        }

        var code = PatronTypeCodePolicy.Derive(patronType.Name, categoryList.Entries.Select(category => category.Code));

        var created = await patronCategories.AddPatronCategoryAsync(code, patronType, cancellationToken);
        if (created != PatronTypeWriteOutcome.Written)
        {
            return Failure(PatronTypeRules.ErrorOf(created));
        }

        var set = await limits.SetPatronTypeLimitsAsync(code, patronType.Limits, cancellationToken);
        if (set != PatronTypeWriteOutcome.Written)
        {
            return Failure(PatronTypeRules.ErrorOf(set));
        }

        return ApplicationResult<PatronTypeResponse>.Success(new PatronTypeResponse(
            code,
            patronType.Name,
            patronType.EnrolmentFee,
            patronType.MembershipMonths,
            patronType.Limits.BookLimit,
            patronType.Limits.LoanDays,
            patronType.Limits.Renewals,
            patronType.Limits.RenewalDays,
            patronType.Limits.FinePerDay,
            patronType.Limits.ReservationsAllowed,
            patronType.Limits.PickupDays,
            PatronMembership.StartingOn(calendar.Today(), patronType.MembershipMonths)?.ExpiryDate,
            patronType.Deposit));
    }

    private static ApplicationResult<PatronTypeResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<PatronTypeResponse>.Failure(new ApplicationError(definition, PatronTypeOperationNames.Add, NoMetadata));
}
