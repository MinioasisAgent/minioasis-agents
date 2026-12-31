namespace Minioasis.Application.Fines.Responses;

/// <summary>
/// What a patron owes, what can be paid now (brief 037, rule 2), the unapplied credit (brief 022, part 3), and
/// the deposit (brief 060, part 3). Every amount is rounded to two decimal places.
/// </summary>
public sealed record PatronFinesResponse(
    decimal Owed,
    decimal Payable,
    decimal UnappliedCredit,
    PatronDepositResponse Deposit);
