using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Renewals.Errors;
using Minioasis.Application.Renewals.Requests;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Renewals.UseCases;

/// <summary>
/// Renews a patron's loan of one book, named by its item number (brief 021, part 3).
/// </summary>
/// <remarks>
/// The request is checked without a call to Koha (rule 1). The renewal itself is <see cref="LoanRenewal"/>, which the
/// renewal by barcode shares.
/// </remarks>
public sealed class RenewLoanUseCase(LoanRenewal renewal) : IUseCase<RenewLoanRequest, LoanResponse>
{
    public Task<ApplicationResult<LoanResponse>> ExecuteAsync(RenewLoanRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        const string operation = RenewalOperationNames.Renew;
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Task.FromResult(LoanRenewal.Failure(PatronErrorDefinitions.InvalidIdentifier, operation));
        }

        if (!ItemId.TryCreate(request.ItemId, out var itemId))
        {
            return Task.FromResult(LoanRenewal.Failure(RenewalErrorDefinitions.InvalidIdentifier, operation));
        }

        return renewal.RenewAsync(patronId, itemId, null, operation, cancellationToken);
    }
}
