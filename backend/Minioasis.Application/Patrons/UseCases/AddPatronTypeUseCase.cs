using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using System.Globalization;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Adds a patron type (brief 004, part 3): checks every field, reads Koha's patron categories, refuses a name that a
/// patron type already has, derives the code, creates the patron category, and sets its circulation rules with the fine
/// cap of brief 051, rule 1, and the price limit of rule 2.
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

    /// <summary>The length of Koha's category code, which the code never exceeds.</summary>
    private const int MaximumCodeLength = 10;

    public async Task<ApplicationResult<PatronTypeResponse>> ExecuteAsync(
        AddPatronTypeRequest request,
        CancellationToken cancellationToken)
    {
        if (!NewPatronType.TryCreate(request, out var patronType, out var invalidField))
        {
            return Failure(PatronTypeRules.ErrorOf(invalidField));
        }

        // Step 1: a name is taken when it equals the name of a patron type, as the list of patron types shows it (brief
        // 003), after the white space around each is removed and without regard to letter case. NewPatronType has
        // already removed the white space around the new name.
        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        if (PatronListRules.PatronTypes(categoryList)
            .Select(category => ListRules.NameOrCode(category.Name, category.Code))
            .Any(existing => string.Equals(existing.Trim(), patronType.Name, StringComparison.OrdinalIgnoreCase)))
        {
            return Failure(PatronTypeErrorDefinitions.NameTaken);
        }

        // Step 2: the code is the first 10 ASCII letters and digits of the name, in upper case, or TYPE without any.
        // When a category of any type has that code, without regard to letter case, the code is the first of the
        // numbers 2, 3, 4, and so on, appended to the start of the first code so that it has at most 10 characters,
        // that no category has.
        var taken = categoryList.Select(category => category.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var letters = new string([.. patronType.Name.Where(char.IsAsciiLetterOrDigit).Take(MaximumCodeLength).Select(char.ToUpperInvariant)]);
        var first = letters.Length == 0 ? "TYPE" : letters;
        var code = first;
        for (var number = 2; taken.Contains(code); number++)
        {
            var suffix = number.ToString(CultureInfo.InvariantCulture);
            code = first[..Math.Min(first.Length, MaximumCodeLength - suffix.Length)] + suffix;
        }

        var fineCap = PatronTypeRules.FineCap(patronType.Deposit, patronType.Limits.BookLimit);
        var fineStopsAtPrice = PatronTypeRules.FineStopsAtPrice(patronType.Deposit, patronType.Limits.BookLimit);
        await patronCategories.AddPatronCategoryAsync(code, patronType, cancellationToken);
        await limits.SetPatronTypeLimitsAsync(code, patronType.Limits, fineCap, fineStopsAtPrice, cancellationToken);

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
            fineCap,
            fineCap,
            fineStopsAtPrice,
            fineStopsAtPrice,
            patronType.Limits.ReservationsAllowed,
            patronType.Limits.PickupDays,
            PatronMembership.StartingOn(calendar.Today(), patronType.MembershipMonths)?.ExpiryDate,
            patronType.Deposit));
    }

    private static ApplicationResult<PatronTypeResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<PatronTypeResponse>.Failure(new ApplicationError(definition, NoMetadata));
}
