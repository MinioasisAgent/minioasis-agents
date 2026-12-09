namespace Minioasis.Application.Members.Errors;

/// <summary>
/// The operation names that the log carries with every failure of the member capability (brief 003, part 3; brief 009, part 3).
/// </summary>
public static class MemberOperationNames
{
    public const string Add = "members.add";
    public const string Get = "members.get";
    public const string ListTypes = "members.list_types";
    public const string ListGroups = "members.list_groups";
    public const string Search = "members.search";
    public const string Update = "members.update";
}
