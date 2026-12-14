using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;
using static Minioasis.Application.Tests.Fines.TestDoubles.ChargeDeferralCalls;

namespace Minioasis.Application.Tests.Fines.UseCases;

/// <summary>
/// The checks and the reads that <c>deferCharge</c> and <c>undeferCharge</c> share (brief 030, rule 5), through both use
/// cases.
/// </summary>
public sealed class DeferralChargeReaderTests
{
    [Fact]
    public async Task A_charge_that_the_patron_does_not_have_is_not_found_and_nothing_is_written()
    {
        var account = new FakePatronAccountGateway { Charge = FinesGatewayResult<AccountCharge>.Failed(FinesGatewayOutcome.ChargeNotFound) };
        var marks = new FakePatronMarkGateway();

        var defer = await DeferAsync(account, marks, "42", "153");
        var undefer = await UndeferAsync(account, marks, "42", "153", [new(7, 153)]);

        AssertError(defer, FineErrorDefinitions.ChargeNotFound, FineOperationNames.Defer);
        AssertError(undefer, FineErrorDefinitions.ChargeNotFound, FineOperationNames.Undefer);
        Assert.Empty(marks.Writes);
    }

    [Theory]
    [InlineData("0", "153", "patrons.invalid_identifier")]
    [InlineData("42", "0", "fines.invalid_identifier")]
    [InlineData("42", "abc", "fines.invalid_identifier")]
    public async Task An_invalid_number_is_refused_without_a_call_to_koha(string patronId, string chargeId, string code)
    {
        var account = new FakePatronAccountGateway();

        var defer = await DeferAsync(account, new FakePatronMarkGateway(), patronId, chargeId);
        var undefer = await UndeferAsync(account, new FakePatronMarkGateway(), patronId, chargeId);

        Assert.Equal(code, defer.Error!.Definition.Code);
        Assert.Equal(code, undefer.Error!.Definition.Code);
        Assert.Empty(account.Calls);
    }
}
