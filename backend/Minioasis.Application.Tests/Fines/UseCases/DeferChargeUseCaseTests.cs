using Minioasis.Application.Fines.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;
using static Minioasis.Application.Tests.Fines.TestDoubles.ChargeDeferralCalls;

namespace Minioasis.Application.Tests.Fines.UseCases;

/// <summary><c>deferCharge</c> (brief 030, rule 5, and part 5).</summary>
public sealed class DeferChargeUseCaseTests
{
    [Fact]
    public async Task Rule_5_a_deferral_reads_the_charge_through_the_patron_and_stores_one_attribute_with_the_charge_number()
    {
        var account = new FakePatronAccountGateway();
        var marks = new FakePatronMarkGateway();

        var result = await DeferAsync(account, marks, "42", "153");

        Assert.True(result.IsSuccess);
        Assert.Equal(["charge"], account.Calls);
        Assert.Equal(42, account.LastPatronId!.Value);
        Assert.Equal(["defer 153"], marks.Writes);
    }

    [Fact]
    public async Task A_charge_that_is_already_deferred_is_refused_without_a_write()
    {
        var marks = new FakePatronMarkGateway();

        var result = await DeferAsync(new FakePatronAccountGateway(), marks, "42", "153", [new(7, 153)]);

        AssertError(result, FineErrorDefinitions.AlreadyDeferred, FineOperationNames.Defer);
        Assert.Empty(marks.Writes);
    }

    [Fact]
    public async Task A_settled_charge_is_refused_without_a_write_also_when_an_old_deferral_names_it()
    {
        var account = new FakePatronAccountGateway { Charge = FinesGatewayResult<AccountCharge>.Read(FakePatronAccountGateway.ChargeOf("OVERDUE", 2m, 0.004m)) };
        var marks = new FakePatronMarkGateway();

        var result = await DeferAsync(account, marks, "42", "153", [new(7, 153)]);

        AssertError(result, FineErrorDefinitions.AlreadySettled, FineOperationNames.Defer);
        Assert.Empty(marks.Writes);
    }

    [Fact]
    public async Task Part_5_a_failed_deferral_is_the_koha_error()
    {
        var marks = new FakePatronMarkGateway { AddOutcome = PatronMarkOutcome.Unavailable };

        var result = await DeferAsync(new FakePatronAccountGateway(), marks, "42", "153");

        AssertError(result, KohaErrorDefinitions.Unavailable, FineOperationNames.Defer);
    }

    [Fact]
    public async Task A_staff_patron_is_not_found()
    {
        var marks = new FakePatronMarkGateway();
        var useCase = new DeferChargeUseCase(
            new DeferralChargeReader(
                new FinesPatronReader(FinesPatrons.Patron("S"), FinesPatrons.Categories()),
                new FakePatronAccountGateway()),
            marks);

        var result = await useCase.ExecuteAsync(new ChargeDeferralRequest("42", "153"), TestContext.Current.CancellationToken);

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Empty(marks.Writes);
    }
}
