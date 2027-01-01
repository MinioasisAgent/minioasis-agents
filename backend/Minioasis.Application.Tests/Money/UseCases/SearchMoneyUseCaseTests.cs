using Minioasis.Application.Money.Requests;
using Minioasis.Application.Money.Responses;
using Minioasis.Application.Money.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Money.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Money.UseCases;

/// <summary><c>searchMoney</c> (brief 061, rules 7 to 9, and part 3). The library's time zone is that of Kuala Lumpur.</summary>
public sealed class SearchMoneyUseCaseTests
{
    private const string Noon = "2026-12-12T12:00:00+08:00";

    private readonly FakeMoneyGateway log = new();

    /// <summary>The kind, the change of the cash, and the change of the deposit of each type of part 3, and the one total that it changes (rule 9).</summary>
    [Theory]
    [InlineData("PAYMENT", "payment", 1, 0, "received", 1)]
    [InlineData("PAYMENT_REVERSED", "payment_reversed", -1, 0, "received", -1)]
    [InlineData("DEPOSIT_OUT", "deposit_handed_back", -1, 0, "handedBack", 1)]
    [InlineData("OUT_REVERSED", "hand_back_reversed", 1, 0, "handedBack", -1)]
    [InlineData("DONATION", "donation", 0, 0, "donated", 1)]
    [InlineData("DONATION_REVERSED", "donation_reversed", 0, 0, "donated", -1)]
    [InlineData("DEPOSIT_KEPT", "deposit_kept", 0, 0, "kept", 1)]
    [InlineData("KEPT_REVERSED", "deposit_kept_reversed", 0, 0, "kept", -1)]
    [InlineData("WRITEOFF", "waiver", 0, 0, "waived", 1)]
    [InlineData("WAIVER_REVERSED", "waiver_reversed", 0, 0, "waived", -1)]
    [InlineData("DEPOSIT", "deposit_collected", 0, 1, "depositsHeld", 1)]
    [InlineData("FROM_DEPOSIT", "from_deposit", 0, -1, "depositsHeld", -1)]
    [InlineData("DEPOSIT_OPENING", "opening_deposit", 0, 0, null, 0)]
    public async Task Rule_9_each_type_changes_the_cash_the_deposit_and_one_total(
        string type,
        string kind,
        int cash,
        int deposit,
        string? total,
        int sign)
    {
        log.With(Noon, type, 12.5m);

        var page = (await SearchAsync()).Value!;

        var entry = Assert.Single(page.Entries);
        Assert.Equal((kind, 12.5m, cash * 12.5m, deposit * 12.5m), (entry.Kind, entry.Amount, entry.Cash, entry.Deposit));
        decimal Of(string name) => total == name ? sign * 12.5m : 0m;
        Assert.Equal(
            new MoneyTotalsResponse(
                Of("received"), Of("handedBack"), Of("received") - Of("handedBack"), Of("donated"), Of("kept"), Of("waived"), Of("depositsHeld")),
            page.Totals);
    }

    /// <summary>
    /// The totals add the whole period and not the page, in cents, and the deposits held add every movement from the
    /// first one to the end of the period (rule 8).
    /// </summary>
    [Fact]
    public async Task Rules_8_and_9_the_totals_cover_the_whole_period_and_the_deposits_held_everything_before_its_end()
    {
        log.With("2026-01-05T10:00:00+08:00", "DEPOSIT", 50m, 7)
            .With("2026-01-05T10:00:01+08:00", "PAYMENT", 150m, 7)
            .With("2026-02-05T10:00:00+08:00", "FROM_DEPOSIT", 20m, 7)
            .With(Noon, "PAYMENT", 0.1m)
            .With(Noon, "PAYMENT", 0.2m)
            .With(Noon, "DEPOSIT", 80m)
            .With(Noon, "DEPOSIT_OUT", 30m, 7)
            .With(Noon, "FROM_DEPOSIT", 30m, 7)
            .With(Noon, "PAYMENT_REVERSED", 0.05m)
            .With("2026-12-13T12:00:00+08:00", "DEPOSIT", 1000m);

        var page = (await SearchAsync(pageSize: 1)).Value!;

        Assert.Equal(new MoneyTotalsResponse(0.25m, 30m, -29.75m, 0m, 0m, 0m, 80m), page.Totals);
        Assert.Equal(6, page.Total);
        Assert.Equal("payment_reversed", Assert.Single(page.Entries).Kind);
    }

    /// <summary>
    /// The day of a mistake keeps its wrong total, and the day of the correction shows the opposite amount (decision 1).
    /// </summary>
    [Fact]
    public async Task Decision_1_a_correction_counts_on_its_own_day_and_a_total_can_be_below_0()
    {
        log.With("2026-12-11T12:00:00+08:00", "PAYMENT", 30m).With(Noon, "PAYMENT_REVERSED", 30m);

        Assert.Equal(30m, (await SearchAsync("2026-12-11", "2026-12-11")).Value!.Totals.Cash);
        Assert.Equal(-30m, (await SearchAsync()).Value!.Totals.Received);
        Assert.Equal(0m, (await SearchAsync("2026-12-11", "2026-12-12")).Value!.Totals.Cash);
    }

    /// <summary>12/12 in Kuala Lumpur begins at 16:00 UTC of 11/12 (rule 8).</summary>
    [Fact]
    public async Task Rule_8_a_day_is_a_day_in_the_librarys_time_zone_from_its_first_to_its_last_second()
    {
        log.With("2026-12-11T15:59:59+00:00", "PAYMENT", 1m)
            .With("2026-12-11T16:00:00+00:00", "PAYMENT", 10m)
            .With("2026-12-12T15:59:59+00:00", "PAYMENT", 100m)
            .With("2026-12-12T16:00:00+00:00", "PAYMENT", 1000m);

        Assert.Equal(110m, (await SearchAsync()).Value!.Totals.Received);
        Assert.Equal("entries 2026-12-12T00:00+08:00 to 2026-12-13T00:00+08:00", log.Calls[0]);
    }

    [Fact]
    public async Task The_first_and_the_last_day_that_a_date_can_name_have_no_limit()
    {
        log.With(Noon, "PAYMENT", 1m);

        Assert.Equal(1, (await SearchAsync("0001-01-01", "9999-12-31")).Value!.Total);
        Assert.Equal("entries - to -", log.Calls[0]);
    }

    /// <summary>The entries stand newest first, and the patrons are read for the page only, each once.</summary>
    [Fact]
    public async Task Step_3_one_page_newest_first_with_its_patrons_and_a_deleted_patron_has_only_a_number()
    {
        log.Patrons[7] = 0m;
        log.With("2026-12-12T09:00:00+08:00", "PAYMENT", 1m, 5)
            .With("2026-12-12T10:00:00+08:00", "PAYMENT", 2m, 7)
            .With("2026-12-12T11:00:00+08:00", "PAYMENT", 3m, 9)
            .With("2026-12-12T11:00:00+08:00", "DEPOSIT", 4m, 7)
            .With("2026-12-12T12:00:00+08:00", "PAYMENT", 5m, 6);

        var page = (await SearchAsync(page: 1, pageSize: 4)).Value!;

        Assert.Equal(5, page.Total);
        Assert.Equal([5m, 4m, 3m, 2m], page.Entries.Select(entry => entry.Amount));
        Assert.Equal(
            [new("6", null, null), new("7", "C7", "Patron 7"), new("9", null, null), new MoneyPatronResponse("7", "C7", "Patron 7")],
            page.Entries.Select(entry => entry.Patron));
        Assert.Equal("patrons 6,7,9", log.Calls[1]);
        Assert.Equal([1m], (await SearchAsync(page: 2, pageSize: 4)).Value!.Entries.Select(entry => entry.Amount));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public async Task A_page_past_the_end_is_empty_keeps_the_totals_and_reads_no_patron(int page)
    {
        log.With(Noon, "PAYMENT", 1m);

        var result = (await SearchAsync(page: page, pageSize: 100)).Value!;

        Assert.Equal((1, 1m), (result.Total, result.Totals.Received));
        Assert.Empty(result.Entries);
        Assert.Single(log.Calls);
    }

    [Theory]
    [InlineData(null, "2026-12-12", 1, 20, "invalid_request")]
    [InlineData("2026-12-12", null, 1, 20, "invalid_request")]
    [InlineData("12/12/2026", "2026-12-12", 1, 20, "invalid_request")]
    [InlineData("2026-12-12", "2026-02-30", 1, 20, "invalid_request")]
    [InlineData("2026-12-12", "2026-12-12", null, 20, "invalid_request")]
    [InlineData("2026-12-12", "2026-12-12", 1, null, "invalid_request")]
    [InlineData("2026-12-12", "2026-12-12", 0, 20, "money.invalid_page")]
    [InlineData("2026-12-12", "2026-12-12", 1, 101, "money.invalid_page")]
    [InlineData("2026-12-13", "2026-12-12", 1, 20, "money.invalid_date_range")]
    public async Task Part_3_a_bad_request_is_refused_without_koha(string? from, string? to, int? page, int? pageSize, string code)
    {
        var result = await SearchAsync(from, to, page, pageSize);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Empty(log.Calls);
    }

    [Theory]
    [InlineData("entries")]
    [InlineData("patrons")]
    public async Task A_failure_of_koha_fails_the_page(string call)
    {
        log.With(Noon, "PAYMENT", 1m);
        (log.Failure, log.FailingCall) = (KohaFailure.Unavailable(), call);

        await Assert.ThrowsAsync<KohaFailedException>(() => SearchAsync());
    }

    private Task<ApplicationResult<MoneyPageResponse>> SearchAsync(
        string? from = "2026-12-12",
        string? to = "2026-12-12",
        int? page = 1,
        int? pageSize = 20) =>
        new SearchMoneyUseCase(log, LibraryCalendars.On())
            .ExecuteAsync(new SearchMoneyRequest(from, to, page, pageSize), TestContext.Current.CancellationToken);
}
