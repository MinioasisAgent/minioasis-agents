using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Tests.Members.TestDoubles;

internal sealed class FakeAddMemberGateway(
    AddMemberGatewayResult result,
    EnrolmentFeePayment payment = EnrolmentFeePayment.Recorded) : IAddMemberGateway
{
    private readonly List<string> calls = [];

    /// <summary>The calls in the order they were made: "add" and "payment".</summary>
    public IReadOnlyList<string> Calls => calls;

    public NewMember? LastMember
    {
        get; private set;
    }

    public MemberId? PaymentMemberId
    {
        get; private set;
    }

    public decimal? PaymentAmount
    {
        get; private set;
    }

    public Task<AddMemberGatewayResult> AddMemberAsync(NewMember member, CancellationToken cancellationToken)
    {
        calls.Add("add");
        LastMember = member;
        return Task.FromResult(result);
    }

    public Task<EnrolmentFeePayment> RecordEnrolmentFeePaymentAsync(
        MemberId memberId,
        decimal amount,
        CancellationToken cancellationToken)
    {
        calls.Add("payment");
        PaymentMemberId = memberId;
        PaymentAmount = amount;
        return Task.FromResult(payment);
    }
}
