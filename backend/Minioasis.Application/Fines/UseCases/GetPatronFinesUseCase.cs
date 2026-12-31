using Minioasis.Application.Deposits.UseCases;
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
/// the deposit held and due (brief 060, part 2, step 2). Minioasis calculates no fine (brief 037, rule 1): what is owed
/// includes the fine so far of each late book, which Koha's nightly job raises.
/// </summary>
public sealed class GetPatronFinesUseCase(
    FinesPatronReader patrons,
    IPatronAccountGateway accounts,
    DepositReader deposits) : IUseCase<GetPatronFinesRequest, PatronFinesResponse>
{
    public async Task<ApplicationResult<PatronFinesResponse>> ExecuteAsync(
        GetPatronFinesRequest request,
        CancellationToken cancellationToken)
    {
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Failure(PatronErrorDefinitions.InvalidIdentifier);
        }

        var (patron, due, patronError) = await patrons.ReadWithDepositDueAsync(patronId, cancellationToken);
        if (patronError is not null)
        {
            return Failure(patronError, patronId);
        }

        var account = await accounts.ReadAccountAsync(patronId, cancellationToken);
        var deposit = await deposits.ReadAsync(patronId, cancellationToken);

        return ApplicationResult<PatronFinesResponse>.Success(new PatronFinesResponse(
            FinesRules.Round(account.Owed),
            FinesRules.Round(FinesRules.Payable(account)),
            FinesRules.Round(account.UnappliedCredit),
            new PatronDepositResponse(
                deposit.Held,
                due,
                deposit.Unpaid,
                deposit.IsUnfinished(patron!.Termination is not null))));
    }

    private static ApplicationResult<PatronFinesResponse> Failure(ApplicationErrorDefinition definition, PatronId? patronId = null) =>
        FinesFailure.Of<PatronFinesResponse>(definition, patronId);
}
