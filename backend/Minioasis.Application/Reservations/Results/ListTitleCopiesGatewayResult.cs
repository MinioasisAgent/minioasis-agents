using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Reservations.Results;

/// <summary>
/// The gateway's answer to a read of a title's copies: every copy and the title when they were read, otherwise the
/// outcome.
/// </summary>
public sealed class ListTitleCopiesGatewayResult
{
    private ListTitleCopiesGatewayResult(ListTitleCopiesOutcome outcome, string? title, IReadOnlyList<TitleCopy>? copies)
    {
        Outcome = outcome;
        Title = title;
        Copies = copies;
    }

    public ListTitleCopiesOutcome Outcome
    {
        get;
    }

    /// <summary>The title, or <c>null</c> when the title has none or no copy.</summary>
    public string? Title
    {
        get;
    }

    public IReadOnlyList<TitleCopy>? Copies
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Copies))]
    public bool IsListed => Outcome == ListTitleCopiesOutcome.Listed;

    public static ListTitleCopiesGatewayResult Listed(string? title, IReadOnlyList<TitleCopy> copies)
    {
        ArgumentNullException.ThrowIfNull(copies);
        return new ListTitleCopiesGatewayResult(ListTitleCopiesOutcome.Listed, title, copies);
    }

    public static ListTitleCopiesGatewayResult Failed(ListTitleCopiesOutcome outcome)
    {
        if (outcome == ListTitleCopiesOutcome.Listed || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new ListTitleCopiesGatewayResult(outcome, null, null);
    }
}
