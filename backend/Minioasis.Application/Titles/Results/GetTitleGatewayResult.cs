using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Results;

/// <summary>
/// The gateway's answer: the title, the day it was added, the time of its last change, and its copies when it was
/// found, otherwise the outcome.
/// </summary>
public sealed class GetTitleGatewayResult
{
    private GetTitleGatewayResult(
        GetTitleOutcome outcome,
        StoredTitle? title,
        DateTimeOffset? lastModified,
        IReadOnlyList<CopyWithCirculation>? copies,
        DateOnly? dateAdded)
    {
        Outcome = outcome;
        Title = title;
        LastModified = lastModified;
        Copies = copies;
        DateAdded = dateAdded;
    }

    public GetTitleOutcome Outcome
    {
        get;
    }

    public StoredTitle? Title
    {
        get;
    }

    /// <summary>
    /// The library system's time of the title's last change, at the offset from UTC that it gave, or <c>null</c> when
    /// it holds none (brief 027, rule 4).
    /// </summary>
    public DateTimeOffset? LastModified
    {
        get;
    }

    /// <summary>The day the library system added the title, or <c>null</c> when it holds none (brief 034, decision 4).</summary>
    public DateOnly? DateAdded
    {
        get;
    }

    /// <summary>Every copy of the title, in the order that the library system returned them.</summary>
    public IReadOnlyList<CopyWithCirculation>? Copies
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Title), nameof(Copies))]
    public bool IsFound => Outcome == GetTitleOutcome.Found;

    public static GetTitleGatewayResult Found(
        StoredTitle title,
        DateTimeOffset? lastModified,
        IReadOnlyList<CopyWithCirculation> copies,
        DateOnly? dateAdded = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(copies);
        return new GetTitleGatewayResult(GetTitleOutcome.Found, title, lastModified, copies, dateAdded);
    }

    public static GetTitleGatewayResult Failed(GetTitleOutcome outcome)
    {
        if (outcome == GetTitleOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new GetTitleGatewayResult(outcome, null, null, null, null);
    }
}
