namespace Minioasis.Application.Members.Models;

/// <summary>
/// The limits that the library system holds for one member type, from its rules for all libraries and all item types
/// (brief 004, part 3, "How the rules are read for the list").
/// </summary>
/// <param name="Code">The code of the member type, as the rules name it.</param>
/// <param name="Limits">The five limits, each null when the rules hold no usable value for it.</param>
public sealed record MemberTypeRuleEntry(string Code, StoredMemberTypeLimits Limits);
