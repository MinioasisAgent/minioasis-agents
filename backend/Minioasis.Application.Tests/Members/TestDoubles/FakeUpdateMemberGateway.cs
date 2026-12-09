using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Tests.Members.TestDoubles;

internal sealed class FakeUpdateMemberGateway(StoredMemberGatewayResult read, UpdateMemberOutcome write) : IUpdateMemberGateway
{
    private readonly List<string> calls = [];

    /// <summary>The calls in the order they were made: "read" and "update".</summary>
    public IReadOnlyList<string> Calls => calls;

    public MemberId? ReadMemberId
    {
        get; private set;
    }

    public MemberId? UpdatedMemberId
    {
        get; private set;
    }

    public NewMember? UpdatedMember
    {
        get; private set;
    }

    public string? UpdatedLibraryCode
    {
        get; private set;
    }

    public Task<StoredMemberGatewayResult> ReadMemberAsync(MemberId memberId, CancellationToken cancellationToken)
    {
        calls.Add("read");
        ReadMemberId = memberId;
        return Task.FromResult(read);
    }

    public Task<UpdateMemberOutcome> UpdateMemberAsync(
        MemberId memberId,
        NewMember member,
        string libraryCode,
        CancellationToken cancellationToken)
    {
        calls.Add("update");
        UpdatedMemberId = memberId;
        UpdatedMember = member;
        UpdatedLibraryCode = libraryCode;
        return Task.FromResult(write);
    }
}
