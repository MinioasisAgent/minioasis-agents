using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Errors;
using Minioasis.Application.Returns.Outcomes;
using Minioasis.Application.Returns.Requests;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using System.Globalization;

namespace Minioasis.Application.Returns.UseCases;

/// <summary>
/// Lists one page of the recent returns (brief 008, part 3, rules 5 to 7; brief 016, part 3, rule 6). When Koha's
/// read fails, nothing is returned in part.
/// </summary>
public sealed class ListRecentReturnsUseCase(IListRecentReturnsGateway gateway) : IUseCase<ListRecentReturnsRequest, RecentReturnsResponse>
{
    public async Task<ApplicationResult<RecentReturnsResponse>> ExecuteAsync(
        ListRecentReturnsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!ListPage.TryParse(request.Page, request.PageSize, out var page))
        {
            return Failure(ReturnErrorDefinitions.InvalidPage);
        }

        var result = await gateway.ListRecentReturnsAsync(page, cancellationToken);
        if (result.IsListed)
        {
            return ApplicationResult<RecentReturnsResponse>.Success(new RecentReturnsResponse(
                result.Total,
                [
                    .. result.Loans.Select(loan => new RecentReturnResponse(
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
