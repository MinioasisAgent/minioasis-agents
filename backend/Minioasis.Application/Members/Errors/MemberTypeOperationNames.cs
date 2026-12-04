namespace Minioasis.Application.Members.Errors;

/// <summary>
/// The operation names that the log carries with every failure of the member type capability (brief 004, part 3).
/// The list of member types keeps the name <see cref="MemberOperationNames.ListTypes"/> of brief 003.
/// </summary>
public static class MemberTypeOperationNames
{
    public const string Add = "member_types.add";
    public const string SetLimits = "member_types.set_limits";
}
