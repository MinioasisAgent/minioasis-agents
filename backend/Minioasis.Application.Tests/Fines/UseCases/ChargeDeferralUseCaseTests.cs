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

namespace Minioasis.Application.Tests.Fines.UseCases;

/// <summary><c>deferCharge</c> and <c>undeferCharge</c> (brief 030, rule 5, and part 5).</summary>
public sealed class ChargeDeferralUseCaseTests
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

    [Fact]
    public async Task Part_5_a_failed_deferral_is_the_koha_error()
    {
        var marks = new FakePatronMarkGateway { AddOutcome = PatronMarkOutcome.Unavailable };

        var result = await DeferAsync(new FakePatronAccountGateway(), marks, "42", "153");

        AssertError(result, KohaErrorDefinitions.Unavailable, FineOperationNames.Defer);
    }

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

    [Fact]
    public async Task A_staff_patron_is_not_found()
    {
        var marks = new FakePatronMarkGateway();
        var useCase = new ChargeDeferralUseCase(
            new FinesPatronReader(FinesPatrons.Patron("S"), FinesPatrons.Categories()),
            new FakePatronAccountGateway(),
            marks);

        var result = await useCase.DeferAsync(new ChargeDeferralRequest("42", "153"), TestContext.Current.CancellationToken);

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Empty(marks.Writes);
    }

    private static void AssertError(ApplicationResult<FinesRecordedResponse> result, ApplicationErrorDefinition expected, string operation)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(expected, result.Error!.Definition);
        Assert.Equal(operation, result.Error.Operation);
    }

    private static ChargeDeferralUseCase UseCase(
        FakePatronAccountGateway account,
        FakePatronMarkGateway marks,
        IReadOnlyList<PatronDeferral>? deferrals) =>
        new(new FinesPatronReader(FinesPatrons.Patron(deferrals: deferrals), FinesPatrons.Categories()), account, marks);

    private static Task<ApplicationResult<FinesRecordedResponse>> DeferAsync(
        FakePatronAccountGateway account,
        FakePatronMarkGateway marks,
        string patronId,
        string chargeId,
        IReadOnlyList<PatronDeferral>? deferrals = null) =>
        UseCase(account, marks, deferrals).DeferAsync(new ChargeDeferralRequest(patronId, chargeId), TestContext.Current.CancellationToken);

    private static Task<ApplicationResult<FinesRecordedResponse>> UndeferAsync(
        FakePatronAccountGateway account,
        FakePatronMarkGateway marks,
        string patronId,
        string chargeId,
        IReadOnlyList<PatronDeferral>? deferrals = null) =>
        UseCase(account, marks, deferrals).UndeferAsync(new ChargeDeferralRequest(patronId, chargeId), TestContext.Current.CancellationToken);
}
