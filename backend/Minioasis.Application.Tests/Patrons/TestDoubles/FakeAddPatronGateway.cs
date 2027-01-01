using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

internal sealed class FakeAddPatronGateway(
    AddPatronGatewayResult result,
    EnrolmentFeePayment payment = EnrolmentFeePayment.Recorded,
    List<string>? log = null) : IAddPatronGateway
{
    private readonly List<string> calls = log ?? [];

    /// <summary>The calls in the order they were made: "add" and "payment", with those of a double that shares the list.</summary>
    public IReadOnlyList<string> Calls => calls;

    public NewPatron? LastPatron
    {
        get; private set;
    }

    public PatronMembership? LastMembership
    {
        get; private set;
    }

    public PaidFee? LastPaidFee
    {
        get; private set;
    }

    public PatronId? PaymentPatronId
    {
        get; private set;
    }

    public decimal? PaymentAmount
    {
        get; private set;
    }

    /// <summary>The charges that the payment named (brief 060, rule 2).</summary>
    public IReadOnlyList<int>? PaidChargeIds
    {
        get; private set;
    }

    public Task<AddPatronGatewayResult> AddPatronAsync(
        NewPatron patron,
        PatronMembership membership,
        PaidFee paidFee,
        CancellationToken cancellationToken)
    {
        calls.Add("add");
        LastPatron = patron;
        LastMembership = membership;
        LastPaidFee = paidFee;
        return Task.FromResult(result);
    }

    public Task<EnrolmentFeePayment> RecordEnrolmentFeePaymentAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken)
    {
        calls.Add("payment");
        PaidChargeIds = chargeIds;
        PaymentPatronId = patronId;
        PaymentAmount = amount;
        return Task.FromResult(payment);
    }
}
