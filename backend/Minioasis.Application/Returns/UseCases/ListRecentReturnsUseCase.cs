using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Errors;
using Minioasis.Application.Returns.Requests;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using System.Globalization;

namespace Minioasis.Application.Returns.UseCases;

/// <summary>
/// Lists one page of the recent returns (brief 008, part 3, rules 5 to 7; brief 016, part 3, rule 6), each with the
/// days by which it was late (brief 044, rule 1). When Koha's read fails, nothing is returned in part.
/// </summary>
public sealed class ListRecentReturnsUseCase(IListRecentReturnsGateway gateway, LibraryCalendar calendar) : IUseCase<ListRecentReturnsRequest, RecentReturnsResponse>
{
    public async Task<ApplicationResult<RecentReturnsResponse>> ExecuteAsync(
        ListRecentReturnsRequest request,
        CancellationToken cancellationToken)
    {
        if (!ListPage.TryParse(request.Page, request.PageSize, out var page))
        {
            return Failure(ReturnErrorDefinitions.InvalidPage);
        }

        var result = await gateway.ListRecentReturnsAsync(page, cancellationToken);
        return ApplicationResult<RecentReturnsResponse>.Success(new RecentReturnsResponse(
            result.Total,
            [
                .. result.Entries.Select(loan => new RecentReturnResponse(
                    loan.BibliographicRecordId?.ToString(CultureInfo.InvariantCulture),
                    loan.Barcode,
                    loan.Title,
                    loan.ReturnedAt,
                    loan.DueAt,
                    ReturnRules.DaysLate(loan.ReturnedAt, loan.DueAt, calendar),
                    ReturnRules.ToResponse(loan.Patron))),
            ]));
    }

    private static ApplicationResult<RecentReturnsResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<RecentReturnsResponse>.Failure(
            new ApplicationError(definition, new Dictionary<string, string>()));
}
