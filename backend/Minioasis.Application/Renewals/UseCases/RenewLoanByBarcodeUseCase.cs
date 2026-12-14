using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Renewals.Errors;
using Minioasis.Application.Renewals.Requests;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Renewals.UseCases;

/// <summary>
/// Renews a patron's loan of one book, found by its barcode (brief 021, part 3).
/// </summary>
/// <remarks>
/// The request is checked without a call to Koha (rule 1). The renewal itself is <see cref="LoanRenewal"/>, which the
/// renewal by item number shares.
/// </remarks>
public sealed class RenewLoanByBarcodeUseCase(LoanRenewal renewal) : IUseCase<RenewLoanByBarcodeRequest, LoanResponse>
{
    public Task<ApplicationResult<LoanResponse>> ExecuteAsync(RenewLoanByBarcodeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        const string operation = RenewalOperationNames.RenewByBarcode;
        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return Task.FromResult(LoanRenewal.Failure(PatronErrorDefinitions.InvalidIdentifier, operation));
        }

        if (request.Barcode is null)
        {
            return Task.FromResult(LoanRenewal.Failure(RenewalErrorDefinitions.InvalidRequest, operation));
        }

        if (!Barcode.TryCreate(request.Barcode, out var barcode))
        {
            return Task.FromResult(LoanRenewal.Failure(RenewalErrorDefinitions.InvalidBarcode, operation));
        }

        return renewal.RenewAsync(patronId, null, barcode, operation, cancellationToken);
    }
}
