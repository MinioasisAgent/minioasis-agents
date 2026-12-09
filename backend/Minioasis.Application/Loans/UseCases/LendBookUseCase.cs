using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Errors;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Loans.UseCases;

/// <summary>
/// Lends a book to a member by the book's barcode (brief 007, part 3).
/// </summary>
/// <remarks>
/// The request is checked without a call to Koha (rule 1). The member is read first, because Koha's availability
/// request answers 500 for a patron that does not exist (rule 2). The gateway then makes the one write, which is
/// never repeated (part 5; EX-010).
/// </remarks>
internal sealed class LendBookUseCase(
    IGetMemberGateway memberGateway,
    ILendBookGateway lendGateway,
    TimeProvider timeProvider) : ILendBookUseCase
{
    private const string ReasonSeparator = ", ";

    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<LoanResponse>> ExecuteAsync(LendBookRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!MemberId.TryCreate(request.MemberId, out var memberId))
        {
            return Failure(MemberErrorDefinitions.InvalidIdentifier);
        }

        if (request.Barcode is null)
        {
            return Failure(LoanErrorDefinitions.InvalidRequest);
        }

        if (!Barcode.TryCreate(request.Barcode, out var barcode))
        {
            return Failure(LoanErrorDefinitions.InvalidBarcode);
        }

        var member = await memberGateway.GetMemberAsync(memberId, cancellationToken);
        if (!member.IsFound)
        {
            return member.Outcome switch
            {
                GetMemberOutcome.NotFound => Failure(MemberErrorDefinitions.NotFound, new Dictionary<string, string> { ["id"] = memberId.ToString() }),
                GetMemberOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed),
                GetMemberOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse),
                GetMemberOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable),
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {member.Outcome}."),
            };
        }

        var result = await lendGateway.LendBookAsync(memberId, barcode, cancellationToken);
        if (result.IsLent)
        {
            return ApplicationResult<LoanResponse>.Success(LoanRules.ToResponse(result.Loan, timeProvider.GetUtcNow()));
        }

        return result.Outcome switch
        {
            LendBookOutcome.ItemNotFound => Failure(LoanErrorDefinitions.ItemNotFound, new Dictionary<string, string> { ["barcode"] = barcode.Value }),
            LendBookOutcome.AlreadyOnLoan => Failure(LoanErrorDefinitions.AlreadyOnLoan),
            LendBookOutcome.MemberExpired => Failure(LoanErrorDefinitions.MemberExpired),
            LendBookOutcome.MemberBlocked => Failure(LoanErrorDefinitions.MemberBlocked),
            LendBookOutcome.MemberOwes => Failure(LoanErrorDefinitions.MemberOwes),
            LendBookOutcome.TooMany => Failure(LoanErrorDefinitions.TooMany),
            LendBookOutcome.OnLoanToAnother => Failure(LoanErrorDefinitions.OnLoanToAnother),
            LendBookOutcome.Reserved => Failure(LoanErrorDefinitions.Reserved),
            LendBookOutcome.NotForLoan => Failure(LoanErrorDefinitions.NotForLoan),
            LendBookOutcome.Refused => Failure(LoanErrorDefinitions.Refused, Reasons(result.Reasons)),
            LendBookOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed),
            LendBookOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse),
            LendBookOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    /// <summary>
    /// Koha's codes, joined by ", ", as the value of <c>{reasons}</c> (rules 4 and 6). When Koha named none, the value
    /// is left out, so that the message's default text, "no reason given", fills the placeholder.
    /// </summary>
    private static IReadOnlyDictionary<string, string> Reasons(IReadOnlyList<string> reasons) =>
        reasons.Count == 0
            ? NoMetadata
            : new Dictionary<string, string> { ["reasons"] = string.Join(ReasonSeparator, reasons) };

    private static ApplicationResult<LoanResponse> Failure(ApplicationErrorDefinition definition) => Failure(definition, NoMetadata);

    private static ApplicationResult<LoanResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<LoanResponse>.Failure(new ApplicationError(definition, LoanOperationNames.Lend, metadata));
}
