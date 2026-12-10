using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Errors;
using Minioasis.Application.Returns.Outcomes;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using System.Globalization;

namespace Minioasis.Application.Returns.UseCases;

/// <summary>
/// Lists the most recent returns (brief 008, part 3, rules 5 to 7). When Koha's read fails, nothing is returned in
/// part.
/// </summary>
internal sealed class ListRecentReturnsUseCase(IListRecentReturnsGateway gateway) : IListRecentReturnsUseCase
{
    /// <summary>The most returns that the list holds (rule 6).</summary>
    public const int MaximumReturns = 20;

    public async Task<ApplicationResult<RecentReturnsResponse>> ExecuteAsync(CancellationToken cancellationToken)
    {
        var result = await gateway.ListRecentReturnsAsync(cancellationToken);
        if (result.IsListed)
        {
            return ApplicationResult<RecentReturnsResponse>.Success(new RecentReturnsResponse(
            [
                .. result.Loans.Take(MaximumReturns).Select(loan => new RecentReturnResponse(
                    loan.BibliographicRecordId?.ToString(CultureInfo.InvariantCulture),
                    loan.Barcode,
                    loan.Title,
                    loan.ReturnedAt,
                    loan.DueAt,
                    ReturnRules.ToResponse(loan.Patron))),
            ]));
        }

        return result.Outcome switch
        {
            ListRecentReturnsOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed),
            ListRecentReturnsOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse),
            ListRecentReturnsOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    private static ApplicationResult<RecentReturnsResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<RecentReturnsResponse>.Failure(
            new ApplicationError(definition, ReturnOperationNames.List, new Dictionary<string, string>()));
}
