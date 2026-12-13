namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// What an edit needs to know about a patron before it writes (brief 009, part 3, rules 4 and 5), and the values that
/// it sends back unchanged (brief 028, rule 4). Each date and the group are as the library system holds them, and
/// <c>null</c> when it holds none.
/// </summary>
/// <param name="CategoryCode">The code of the patron's category, which may be of the category type "Staff".</param>
/// <param name="LibraryCode">The code of the patron's current library, which the edit sends back unchanged.</param>
/// <param name="DateEnrolled">The registration date, which the edit sends back unchanged.</param>
/// <param name="ExpiryDate">The expiration date, which the edit sends back unchanged.</param>
/// <param name="Group">The group, which Minioasis no longer shows, and which the edit sends back unchanged.</param>
/// <param name="Attributes">Every attribute of the patron, in the order the library system gave them.</param>
public sealed record StoredPatron(
    string CategoryCode,
    string LibraryCode,
    string? DateEnrolled,
    string? ExpiryDate,
    string? Group,
    IReadOnlyList<PatronAttribute> Attributes);
