using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Returns.Results;

/// <summary>
/// The gateway's answer to a return: the recorded return when the book was returned, otherwise the outcome.
/// </summary>
public sealed class ReturnBookGatewayResult
{
    private ReturnBookGatewayResult(ReturnBookOutcome outcome, ReturnedBook? book)
    {
        Outcome = outcome;
        Book = book;
    }

    public ReturnBookOutcome Outcome
    {
        get;
    }

    public ReturnedBook? Book
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Book))]
    public bool IsReturned => Outcome == ReturnBookOutcome.Returned;

    public static ReturnBookGatewayResult Returned(ReturnedBook book)
    {
        ArgumentNullException.ThrowIfNull(book);
        return new ReturnBookGatewayResult(ReturnBookOutcome.Returned, book);
    }

    public static ReturnBookGatewayResult Failed(ReturnBookOutcome outcome)
    {
        if (outcome == ReturnBookOutcome.Returned || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ReturnBookGatewayResult(outcome, null);
    }
}
