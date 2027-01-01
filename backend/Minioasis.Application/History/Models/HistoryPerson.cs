namespace Minioasis.Application.History.Models;

/// <summary>
/// A patron that the library system holds: the number, and the card number, the first name, and the last name, each
/// <c>null</c> when it holds none.
/// </summary>
public sealed record HistoryPerson(int Number, string? CardNumber, string? FirstName, string? LastName)
{
    /// <summary>
    /// "{first name} {last name}", or the one of them that the library system holds, or <c>null</c> when it holds neither
    /// (brief 049, rule 4). A part that holds only white space is not held.
    /// </summary>
    public string? Name
    {
        get
        {
            var parts = new[] { FirstName, LastName }.Where(part => !string.IsNullOrWhiteSpace(part)).ToList();
            return parts.Count == 0 ? null : string.Join(' ', parts);
        }
    }
}
