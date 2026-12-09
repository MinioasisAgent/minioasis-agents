using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Responses;

namespace Minioasis.Application.Returns.UseCases;

/// <summary>
/// The rules that both return operations apply to a person (brief 008, part 3, rule 5).
/// </summary>
internal static class ReturnRules
{
    /// <summary>
    /// The person as the client sees them. The name is the first name, a space, and the last name; when Koha holds
    /// only one part, the name is that part. A part that is missing or holds only white space is not held.
    /// </summary>
    public static ReturnPersonResponse? ToResponse(ReturnPatron? patron) =>
        patron is null
            ? null
            : new ReturnPersonResponse(patron.Id.ToString(), patron.CardNumber, Name(patron.FirstName, patron.LastName));

    private static string Name(string? firstName, string? lastName) =>
        string.Join(' ', new[] { firstName, lastName }.Where(part => !string.IsNullOrWhiteSpace(part)));
}
