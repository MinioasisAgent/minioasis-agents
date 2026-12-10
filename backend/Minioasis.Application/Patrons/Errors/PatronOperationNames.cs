namespace Minioasis.Application.Patrons.Errors;

/// <summary>
/// The operation names that the log carries with every failure of the patron capability (brief 003, part 3; brief 009, part 3).
/// </summary>
public static class PatronOperationNames
{
    public const string Add = "patrons.add";
    public const string Get = "patrons.get";
    public const string ListTypes = "patrons.list_types";
    public const string ListGroups = "patrons.list_groups";
    public const string Search = "patrons.search";
    public const string Update = "patrons.update";
}
