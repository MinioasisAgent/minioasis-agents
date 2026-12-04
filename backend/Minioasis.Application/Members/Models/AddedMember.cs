namespace Minioasis.Application.Members.Models;

/// <summary>
/// The member that the library system created, with the names as it stored them.
/// </summary>
public sealed record AddedMember(MemberId Id, string CardNumber, string FirstName, string LastName);
