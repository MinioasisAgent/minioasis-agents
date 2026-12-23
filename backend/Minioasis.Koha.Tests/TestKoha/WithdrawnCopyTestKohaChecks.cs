using Minioasis.Application.History.Models;
using Minioasis.Application.History.Requests;
using Minioasis.Application.History.Responses;
using Minioasis.Application.History.UseCases;
using Minioasis.Application.Returns.Requests;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 055, part 3, against the test Koha (TS-013). They run the use cases of Application with the Koha
/// integration, as Api does. Each creates a title with a copy. The check of a lent copy also creates a patron of
/// the type <c>FREE</c>, and the check of a reserved copy two patrons of the type <c>RESCHECK</c>, because patrons of
/// <c>FREE</c> may not reserve on the test Koha. Each check removes what it created. The check-ins need <c>BlockReturnOfWithdrawnItems</c> on,
/// the reservation needs <c>HoldsAutoFill</c> on, and the history needs <c>CataloguingLog</c> on. The checks skip
/// themselves when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
[Collection(WholeListCollection.Name)]
public sealed class WithdrawnCopyTestKohaChecks
{
    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rules_055_1_2_4_and_5_a_copy_is_withdrawn_not_checked_in_put_back_and_both_events_are_in_the_history()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);

        // Rule 1: the copy is withdrawn, and withdrawing it again writes nothing.
        AssertSuccess(await WithdrawAsync(host, record));
        Assert.Equal(["withdrawn"], await StatusAsync(host, record));
        Assert.Equal(1, await WithdrawnAsync(client, record));
        var writes = Writes(host);
        AssertSuccess(await WithdrawAsync(host, record));
        Assert.Equal(writes, Writes(host));

        // Rule 5: Koha refuses the check-in of the withdrawn copy.
        AssertError(await ReturnAsync(host, record), "returns.withdrawn");

        // Rule 2: the copy is put back, and putting it back again writes nothing.
        AssertSuccess(await PutBackAsync(host, record));
        Assert.Equal(["available"], await StatusAsync(host, record));
        Assert.Equal(0, await WithdrawnAsync(client, record));
        writes = Writes(host);
        AssertSuccess(await PutBackAsync(host, record));
        Assert.Equal(writes, Writes(host));

        // Rule 4: a shelf mark "Withdrawn" is no event. Koha's log row of this change is the newest row below.
        await ChangeItemAsync(client, record, new
        {
            callnumber = "Withdrawn"
        });

        // Rule 4: both events, newest first, with the title and the barcode, for the one choice and for every event.
        var chosen = await HistoryAsync(host, record, "withdrawnOrPutBack");
        Assert.Equal([HistoryEventKind.PutBack, HistoryEventKind.Withdrawn], chosen.Events.Select(entry => entry.Kind));
        Assert.All(chosen.Events, entry => Assert.Equal((record.Title, record.Barcode), (entry.Title, entry.Barcode)));
        Assert.Equal(2, chosen.Total);
        var every = await HistoryAsync(host, record);
        Assert.Equal(
            [HistoryEventKind.PutBack, HistoryEventKind.Withdrawn, HistoryEventKind.CopyAdded],
            every.Events.Select(entry => entry.Kind));

        // The same without the barcode, as the page "History" opens: the whole log can be read, and this copy's events are
        // on its first page, because this check runs alone.
        Assert.Equal(
            [HistoryEventKind.PutBack, HistoryEventKind.Withdrawn, HistoryEventKind.CopyAdded],
            (await HistoryAsync(host, null)).Events.Where(entry => entry.Barcode == record.Barcode).Select(entry => entry.Kind));
        Assert.Equal(
            [HistoryEventKind.PutBack, HistoryEventKind.Withdrawn],
            (await HistoryAsync(host, null, "withdrawnOrPutBack")).Events.Where(entry => entry.Barcode == record.Barcode).Select(entry => entry.Kind));

        // Rule 4: a change in Koha of both values at once is "Marked lost", and the choice of withdrawals leaves it out.
        await ChangeItemAsync(client, record, new
        {
            withdrawn = 1,
            lost_status = 1
        });
        Assert.Equal(
            [HistoryEventKind.PutBack, HistoryEventKind.Withdrawn],
            (await HistoryAsync(host, record, "withdrawnOrPutBack")).Events.Select(entry => entry.Kind));
        Assert.Equal([HistoryEventKind.MarkedLost], (await HistoryAsync(host, record, "lostOrFound")).Events.Select(entry => entry.Kind));
    }

    [Fact]
    public async Task Rules_055_1_and_2_a_lent_copy_is_not_withdrawn_and_one_that_is_withdrawn_is_put_back_and_then_checked_in()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var returns = new TestKohaReturns(client);
        returns.CheckedOut(record.ItemId);
        await CheckOutAsync(client, record.ItemId, await TitleTestKohaChecks.CreatePatronAsync(client, patrons));

        var writes = Writes(host);
        AssertError(await WithdrawAsync(host, record), "titles.copy_on_loan");
        Assert.Equal(writes, Writes(host));
        Assert.Equal(0, await WithdrawnAsync(client, record));

        // Decision 4: only a change in Koha itself makes a lent copy withdrawn. Staff cannot check it in until they put
        // it back.
        try
        {
            await ChangeItemAsync(client, record, new
            {
                withdrawn = 1
            });
            AssertError(await ReturnAsync(host, record), "returns.withdrawn");
            AssertSuccess(await PutBackAsync(host, record));
            Assert.Equal(["checked_out"], await StatusAsync(host, record));
            var returned = await ReturnAsync(host, record);
            Assert.True(returned.IsSuccess, $"Expected the return, got {returned.Error?.Definition.Code}.");
        }
        finally
        {
            // Koha checks in no withdrawn copy, so the clean-up could not end the loan otherwise.
            await ChangeItemAsync(client, record, new
            {
                withdrawn = 0
            });
        }
    }

    [Fact]
    public async Task Rule_055_1_a_copy_set_aside_for_a_patron_is_not_withdrawn()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var holds = new TestKohaHolds(client);
        await using var returns = new TestKohaReturns(client);
        returns.CheckedOut(record.ItemId);
        await ReservationTestKohaChecks.PreparePatronTypeAsync(host, client);
        var borrower = await ReservationTestKohaChecks.CreatePatronAsync(client, patrons);
        var reader = await ReservationTestKohaChecks.CreatePatronAsync(client, patrons);

        // The check-in of the lent copy sets it aside for the reader.
        await CheckOutAsync(client, record.ItemId, borrower.Id);
        await holds.PlaceAsync(reader.Id, record.BiblioId);
        await returns.ReturnAsync(record.ItemId);
        Assert.Equal("W", await holds.StatusAsync());

        var writes = Writes(host);
        AssertError(await WithdrawAsync(host, record), "titles.copy_set_aside");
        Assert.Equal(writes, Writes(host));
        Assert.Equal(0, await WithdrawnAsync(client, record));
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>The number of requests other than GET that were sent to Koha so far.</summary>
    private static int Writes(TestKohaHost host) => host.Api.Exchanges.Count(exchange => exchange.Method != HttpMethod.Get);

    private static void AssertSuccess(ApplicationResult<CopyChangedResponse> result) =>
        Assert.True(result.IsSuccess, $"Expected success, got {result.Error?.Definition.Code}.");

    private static void AssertError<TResponse>(ApplicationResult<TResponse> result, string code)
        where TResponse : class =>
        Assert.Equal(code, result.Error?.Definition.Code);

    private static string TitleId(TestKohaRecord record) => record.BiblioId.ToString(CultureInfo.InvariantCulture);

    private static string CopyId(TestKohaRecord record) => record.ItemId.ToString(CultureInfo.InvariantCulture);

    private static Task<ApplicationResult<CopyChangedResponse>> WithdrawAsync(TestKohaHost host, TestKohaRecord record) =>
        host.Resolve<WithdrawCopyUseCase>()
            .ExecuteAsync(new WithdrawCopyRequest(TitleId(record), CopyId(record)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static Task<ApplicationResult<CopyChangedResponse>> PutBackAsync(TestKohaHost host, TestKohaRecord record) =>
        host.Resolve<PutBackCopyUseCase>()
            .ExecuteAsync(new PutBackCopyRequest(TitleId(record), CopyId(record)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static Task<ApplicationResult<BookReturnResponse>> ReturnAsync(TestKohaHost host, TestKohaRecord record) =>
        host.Resolve<ReturnBookUseCase>()
            .ExecuteAsync(new ReturnBookRequest(record.Barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    /// <summary>The status of the title's one copy, as <c>getTitle</c> returns it.</summary>
    private static async Task<IReadOnlyList<string>> StatusAsync(TestKohaHost host, TestKohaRecord record)
    {
        var result = await host.Resolve<GetTitleUseCase>()
            .ExecuteAsync(new GetTitleRequest(TitleId(record)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the title, got {result.Error?.Definition.Code}.");
        return Assert.Single(result.Value.Copies).Status;
    }

    /// <summary>The newest 20 events of the chosen kinds: of the copy, by its barcode, or of every record for <c>null</c>.</summary>
    private static async Task<HistoryPageResponse> HistoryAsync(TestKohaHost host, TestKohaRecord? record, params string[] events)
    {
        var result = await host.Resolve<SearchHistoryUseCase>()
            .ExecuteAsync(new SearchHistoryRequest(events, "newestFirst", null, null, null, 1, 20, null, record?.Barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the history, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    /// <summary>Koha's own <c>withdrawn</c> of the item, read without the application.</summary>
    private static async Task<int> WithdrawnAsync(HttpClient client, TestKohaRecord record)
    {
        using var response = await client.GetAsync($"items/{record.ItemId}", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("withdrawn").GetInt32();
    }

    /// <summary>Changes the item with <c>updateBiblioItem</c> of the official contract, without the application.</summary>
    private static async Task ChangeItemAsync(HttpClient client, TestKohaRecord record, object change)
    {
        using var response = await client.PutAsJsonAsync($"biblios/{record.BiblioId}/items/{record.ItemId}", change, CancellationToken.None);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>Lends the item with <c>addCheckout</c> of the official contract, without the application.</summary>
    private static async Task CheckOutAsync(HttpClient client, int itemId, int patronId)
    {
        using var response = await client.PostAsJsonAsync(
            "checkouts",
            new
            {
                item_id = itemId,
                patron_id = patronId,
                library_id = TestKohaHost.LibraryId
            },
            Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}
