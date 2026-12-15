using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// Shows what a patron owes and the unapplied credit (brief 022, rule 2), what can be paid now (brief 037, rule 2), and
/// what the deferred charges owe (brief 030, step 7), from one read of the patron's account. Minioasis calculates no
/// fine (brief 037, rule 1): what is owed includes the fine so far of each late book, which Koha's nightly job raises.
/// </summary>
public sealed class GetPatronFinesUseCase(
    FinesPatronReader patrons,
    IPatronAccountGateway accounts) : IUseCase<GetPatronFinesRequest, PatronFinesResponse>
{
    public async Task<ApplicationResult<PatronFinesResponse>> ExecuteAsync(
        GetPatronFinesRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        var (patron, patronError) = await patrons.ReadAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
        }

        var account = await accounts.ReadAccountAsync(patronId, cancellationToken);
        if (!account.IsRead)
        {
            return Failure(FinesRules.ErrorOf(account.Outcome));
        }

        return ApplicationResult<PatronFinesResponse>.Success(new PatronFinesResponse(
            FinesRules.Round(account.Value.Owed),
            FinesRules.Round(FinesRules.Payable(account.Value)),
            FinesRules.Round(account.Value.UnappliedCredit),
            FinesRules.Round(FinesRules.DeferredOwed(patron!, account.Value))));
    }

    private static ApplicationResult<PatronFinesResponse> Failure(ApplicationErrorDefinition definition, PatronId? patronId = null) =>
        FinesFailure.Of<PatronFinesResponse>(definition, FineOperationNames.Get, patronId);
}
