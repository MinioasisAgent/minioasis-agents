namespace Minioasis.Application.Members.Models;

/// <summary>
/// What an edit needs to know about a patron before it writes (brief 009, part 3, rules 4 and 5).
/// </summary>
/// <param name="CategoryCode">The code of the patron's category, which may be of the category type "Staff".</param>
/// <param name="LibraryCode">The code of the patron's current library, which the edit sends back unchanged.</param>
public sealed record StoredMember(string CategoryCode, string LibraryCode);
