using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;
using static Minioasis.Application.Tests.Fines.TestDoubles.ChargeDeferralCalls;

namespace Minioasis.Application.Tests.Fines.UseCases;

/// <summary><c>undeferCharge</c> (brief 030, rule 5, and part 5).</summary>
public sealed class UndeferChargeUseCaseTests
{
    [Fact]
    public async Task Rule_5_undo_deletes_every_deferral_of_the_charge_and_no_other()
    {
        var marks = new FakePatronMarkGateway();

        var result = await UndeferAsync(new FakePatronAccountGateway(), marks, "42", "153", [new(7, 153), new(8, 154), new(9, 153)]);

        Assert.True(result.IsSuccess);
        Assert.Equal(["undefer 7", "undefer 9"], marks.Writes);
    }

    [Fact]
    public async Task Undo_of_a_charge_that_is_not_deferred_is_refused_without_a_write()
    {
        var marks = new FakePatronMarkGateway();

        var result = await UndeferAsync(new FakePatronAccountGateway(), marks, "42", "153", [new(8, 154)]);

        AssertError(result, FineErrorDefinitions.NotDeferred, FineOperationNames.Undefer);
        Assert.Empty(marks.Writes);
    }

    [Fact]
    public async Task Undo_of_a_settled_charge_is_not_deferred_because_its_deferral_is_ignored()
    {
        var account = new FakePatronAccountGateway { Charge = FinesGatewayResult<AccountCharge>.Read(FakePatronAccountGateway.ChargeOf("OVERDUE", 2m, 0m)) };
        var marks = new FakePatronMarkGateway();

        var result = await UndeferAsync(account, marks, "42", "153", [new(7, 153)]);

        AssertError(result, FineErrorDefinitions.NotDeferred, FineOperationNames.Undefer);
        Assert.Empty(marks.Writes);
    }

    [Fact]
    public async Task Part_5_undo_stops_at_the_first_deletion_that_fails_with_the_koha_error()
    {
        var marks = new FakePatronMarkGateway { RemoveOutcome = PatronMarkOutcome.Unavailable };

        var result = await UndeferAsync(new FakePatronAccountGateway(), marks, "42", "153", [new(7, 153), new(9, 153)]);

        AssertError(result, KohaErrorDefinitions.Unavailable, FineOperationNames.Undefer);
        Assert.Equal(["undefer 7"], marks.Writes);
    }
}
