using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Minioasis.Application.Loans.Models;

/// <summary>
/// The library system's number for one loan (Koha's <c>checkout_id</c>): a whole number from 1 to 2147483647. Only the
/// library system issues it, so it is never read from a client.
/// </summary>
public sealed record LoanId
{
    private LoanId(int value)
    {
        Value = value;
    }

    public int Value
    {
        get;
    }

    /// <summary>Accepts a positive number, such as one that Koha returned.</summary>
    public static bool TryCreate(int value, [NotNullWhen(true)] out LoanId? loanId)
    {
        loanId = value > 0 ? new LoanId(value) : null;
        return loanId is not null;
    }

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
