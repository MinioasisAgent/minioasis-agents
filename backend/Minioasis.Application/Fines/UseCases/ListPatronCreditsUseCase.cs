using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using System.Globalization;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Lists one page of a patron's payments, waivers, and other credits in Koha's order, each with its kind, and each
/// waiver with its reason (brief 022, step 9, and rule 8).
/// </summary>
public sealed class ListPatronCreditsUseCase(FinesPatronReader patrons, IPatronAccountGateway accounts)
    : IUseCase<ListPatronCreditsRequest, CreditPageResponse>
{
    public async Task<ApplicationResult<CreditPageResponse>> ExecuteAsync(
        ListPatronCreditsRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        if (!ListPage.TryParse(request.Page, request.PageSize, out var page))
        {
            return Failure(FineErrorDefinitions.InvalidPage);
        }

        var (_, patronError) = await patrons.ReadAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
        }

        var credits = await accounts.ListCreditsAsync(patronId, page, cancellationToken);

        return ApplicationResult<CreditPageResponse>.Success(new CreditPageResponse(
            credits.Total,
            [
                .. credits.Entries.Select(credit => new CreditResponse(
                    credit.Id.ToString(CultureInfo.InvariantCulture),
                    credit.Date,
                    FinesRules.CreditKind(credit.CreditType),
                    FinesRules.Round(credit.Amount),
                    FinesRules.WaiverReason(credit))),
            ]));
    }

    private static ApplicationResult<CreditPageResponse> Failure(ApplicationErrorDefinition definition, PatronId? patronId = null) =>
        FinesFailure.Of<CreditPageResponse>(definition, patronId);
}
