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
/// Lists one page of a patron's payments, waivers, and other credits in Koha's order, each with its kind (brief 022,
/// step 9, and rule 8).
/// </summary>
public sealed class ListPatronCreditsUseCase(FinesPatronReader patrons, IPatronAccountGateway accounts)
    : IUseCase<ListPatronCreditsRequest, CreditPageResponse>
{
    public async Task<ApplicationResult<CreditPageResponse>> ExecuteAsync(
        ListPatronCreditsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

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
        if (!credits.IsRead)
        {
            return Failure(FinesRules.ErrorOf(credits.Outcome));
        }

        return ApplicationResult<CreditPageResponse>.Success(new CreditPageResponse(
            credits.Value.Total,
            [
                .. credits.Value.Entries.Select(credit => new CreditResponse(
                    credit.Id.ToString(CultureInfo.InvariantCulture),
                    credit.Date,
                    FinesRules.CreditKind(credit.CreditType),
                    FinesRules.Round(credit.Amount))),
            ]));
    }

    private static ApplicationResult<CreditPageResponse> Failure(ApplicationErrorDefinition definition, PatronId? patronId = null) =>
        FinesFailure.Of<CreditPageResponse>(definition, FineOperationNames.ListCredits, patronId);
}
