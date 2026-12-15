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
/// Lists one page of a patron's charges in Koha's order, each with its kind (brief 022, step 8, and rule 8) and whether
/// it is deferred (brief 030, rule 5) and whether it is still on loan (brief 037, rule 2).
/// </summary>
public sealed class ListPatronChargesUseCase(FinesPatronReader patrons, IPatronAccountGateway accounts)
    : IUseCase<ListPatronChargesRequest, ChargePageResponse>
{
    public async Task<ApplicationResult<ChargePageResponse>> ExecuteAsync(
        ListPatronChargesRequest request,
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

        var (patron, patronError) = await patrons.ReadAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
        }

        var charges = await accounts.ListChargesAsync(patronId, page, cancellationToken);
        if (!charges.IsRead)
        {
            return Failure(FinesRules.ErrorOf(charges.Outcome));
        }

        return ApplicationResult<ChargePageResponse>.Success(new ChargePageResponse(
            charges.Value.Total,
            [
                .. charges.Value.Entries.Select(charge => new ChargeResponse(
                    charge.Id.ToString(CultureInfo.InvariantCulture),
                    charge.Date,
                    FinesRules.ChargeKind(charge.DebitType),
                    charge.ItemId?.ToString(CultureInfo.InvariantCulture),
                    charge.Title,
                    charge.Barcode,
                    FinesRules.Round(charge.Amount),
                    FinesRules.Round(charge.Owed),
                    FinesRules.IsDeferred(patron!, charge.Id, charge.Owed),
                    FinesRules.IsStillOnLoan(charge.Status, charge.CheckoutId))),
            ]));
    }

    private static ApplicationResult<ChargePageResponse> Failure(ApplicationErrorDefinition definition, PatronId? patronId = null) =>
        FinesFailure.Of<ChargePageResponse>(definition, FineOperationNames.ListCharges, patronId);
}
