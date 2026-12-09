using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Results;

/// <summary>
/// The gateway's answer: the title and its copies when it was found, otherwise the outcome.
/// </summary>
public sealed class GetTitleGatewayResult
{
    private GetTitleGatewayResult(GetTitleOutcome outcome, StoredTitle? title, IReadOnlyList<StoredCopy>? copies)
    {
        Outcome = outcome;
        Title = title;
        Copies = copies;
    }

    public GetTitleOutcome Outcome
    {
        get;
    }

    public StoredTitle? Title
    {
        get;
    }

    /// <summary>Every copy of the title, in the order that the library system returned them.</summary>
    public IReadOnlyList<StoredCopy>? Copies
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Title), nameof(Copies))]
    public bool IsFound => Outcome == GetTitleOutcome.Found;

    public static GetTitleGatewayResult Found(StoredTitle title, IReadOnlyList<StoredCopy> copies)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(copies);
        return new GetTitleGatewayResult(GetTitleOutcome.Found, title, copies);
    }

    public static GetTitleGatewayResult Failed(GetTitleOutcome outcome)
    {
        if (outcome == GetTitleOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new GetTitleGatewayResult(outcome, null, null);
    }
}
