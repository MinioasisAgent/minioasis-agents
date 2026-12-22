using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Changes the limits of a patron type (brief 004, part 3): checks the seven limits, reads Koha's patron categories,
/// answers "not found" unless a category that is not of the type "Staff" has exactly the code of the address, reads
/// the type's rules, refuses a fine per day that differs from a usable fine that Koha already holds (brief 028, rule
/// 6), and sets all seven limits with the fine cap of brief 051, rule 1, from the deposit of the type's category and
/// the book limit of the request, and with the price limit from the same deposit (rule 2).
/// </summary>
public sealed class SetPatronTypeLimitsUseCase(
    IListPatronCategoriesGateway categories,
    IListPatronTypeLimitsGateway storedLimits,
    ISetPatronTypeLimitsGateway limits) : IUseCase<SetPatronTypeLimitsRequest, SetPatronTypeLimitsResponse>
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<SetPatronTypeLimitsResponse>> ExecuteAsync(
        SetPatronTypeLimitsRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronTypeLimits.TryCreate(request, out var patronTypeLimits, out var invalidField))
        {
            return Failure(PatronTypeRules.ErrorOf(invalidField));
        }

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        var patronType = PatronListRules.PatronTypes(categoryList)
            .FirstOrDefault(category => string.Equals(category.Code, request.Id, StringComparison.Ordinal));
        if (patronType is null)
        {
            return Failure(PatronTypeErrorDefinitions.NotFound);
        }

        var rules = await storedLimits.ListPatronTypeLimitsAsync(cancellationToken);
        var storedFine = rules
            .FirstOrDefault(entry => string.Equals(entry.Code, patronType.Code, StringComparison.Ordinal))?
            .Limits.FinePerDay;
        if (storedFine is { } fine && Cents(fine) != Cents(patronTypeLimits.FinePerDay))
        {
            return Failure(PatronTypeErrorDefinitions.FineFixed);
        }

        await limits.SetPatronTypeLimitsAsync(
            patronType.Code,
            patronTypeLimits,
            PatronTypeRules.FineCap(patronType.DepositOrZero, patronTypeLimits.BookLimit),
            PatronTypeRules.FineStopsAtPrice(patronType.DepositOrZero, patronTypeLimits.BookLimit),
            cancellationToken);
        return ApplicationResult<SetPatronTypeLimitsResponse>.Success(new SetPatronTypeLimitsResponse(patronType.Code));
    }

    /// <summary>An amount in whole cents, so that 0.5 and 0.50 are the same fine (brief 028, rule 6).</summary>
    private static decimal Cents(decimal amount) => decimal.Round(amount * 100m, MidpointRounding.AwayFromZero);

    private static ApplicationResult<SetPatronTypeLimitsResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<SetPatronTypeLimitsResponse>.Failure(
            new ApplicationError(definition, NoMetadata));
}
