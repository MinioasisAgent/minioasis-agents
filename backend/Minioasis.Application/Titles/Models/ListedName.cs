using Minioasis.Application.Shared.Errors;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The result of checking a publisher or a source against its catalogue list (brief 026, rule 5): the name as the
/// library system spells it, or the error that refuses the value.
/// </summary>
internal sealed class ListedName
{
    private ListedName(string? name, ApplicationErrorDefinition? error)
    {
        Name = name;
        Error = error;
    }

    public string? Name
    {
        get;
    }

    public ApplicationErrorDefinition? Error
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(Name))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsListed => Error is null;

    public static ListedName Listed(string name) => new(name, null);

    public static ListedName Refused(ApplicationErrorDefinition error) => new(null, error);
}
