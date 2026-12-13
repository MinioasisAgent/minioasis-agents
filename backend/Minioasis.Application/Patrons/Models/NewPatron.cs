using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Shared.Errors;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// A patron to add, after every rule of brief 003, part 3, has passed: the fields that staff enter, and the code of
/// the patron type. The backend sets the dates (brief 028, rule 1).
/// </summary>
public sealed class NewPatron
{
    private NewPatron(PatronDetails details, string patronTypeId)
    {
        Details = details;
        PatronTypeId = patronTypeId;
    }

    public PatronDetails Details
    {
        get;
    }

    public string PatronTypeId
    {
        get;
    }

    /// <summary>
    /// Checks the fields in the order of the properties of <c>NewPatron</c> in the contract, and stops at the first
    /// that is not valid.
    /// </summary>
    public static bool TryCreate(
        AddPatronRequest request,
        [NotNullWhen(true)] out NewPatron? patron,
        [NotNullWhen(false)] out ApplicationErrorDefinition? error)
    {
        ArgumentNullException.ThrowIfNull(request);
        error = PatronDetails.Check(request, withPatronType: true, out var details, out var patronTypeId);
        patron = details is null ? null : new NewPatron(details, patronTypeId);
        return error is null;
    }
}
