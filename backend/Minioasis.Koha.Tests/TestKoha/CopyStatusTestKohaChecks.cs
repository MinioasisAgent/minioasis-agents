using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The check of brief 027, part 3, against the test Koha (TS-013), with the borrower of rule 5. It runs the use cases of Application with the Koha
/// integration, as Api does. It creates a title with one copy and a patron, checks the copy out and returns it, and
/// deletes them all. It needs the item type <c>TEST</c> and the patron type <c>FREE</c> (<c>koha-config.md</c>), and
/// skips itself when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class CopyStatusTestKohaChecks
{
    /// <summary>The one item type of the test Koha (<c>koha-config.md</c>).</summary>
    private const string MaterialType = "TEST";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rules_027_1_to_5_a_copy_shows_checked_out_and_its_borrower_while_lent_and_available_without_one_after_the_return()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var patrons = new TestKohaPatrons(client);
        await using var returns = new TestKohaReturns(client);
        var unique = TestKohaTitles.UniqueBarcode();

        var added = await host.Resolve<AddTitleUseCase>()
            .ExecuteAsync(
                new AddTitleRequest
                {
                    Title = $"Minioasis test Koha check of brief 027, {unique}",
                    MaterialTypeId = MaterialType,
                    NoIsbn = true,
                    NoAuthor = true,
                    LanguageIds = ["chi"],
                },
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(added.IsSuccess, $"Expected a title, got {added.Error?.Definition.Code}.");
        var titleId = added.Value.Id;
        titles.Created(titleId);

        var barcode = TestKohaTitles.UniqueBarcode();
        var copy = await host.Resolve<AddCopyUseCase>()
            .ExecuteAsync(new AddCopyRequest(titleId) { Barcode = barcode }, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(copy.IsSuccess, $"Expected a copy, got {copy.Error?.Definition.Code}.");
        var copyId = int.Parse(copy.Value.Id, CultureInfo.InvariantCulture);
        returns.CheckedOut(copyId);

        // Before any loan: Koha's status is "available", and nothing was checked out.
        var before = await GetTitleAsync(host, titleId);
        AssertCopy(before, ["available"], 0, null);
        Assert.Null(Assert.Single(before.Copies).Borrower);
        Assert.Equal((0, (DateOnly?)null), (before.CheckoutCount, before.LastCheckout));

        // Rule 4: the last modified time is Koha's timestamp of the title, at the offset that Koha wrote.
        var timestamp = await TimestampAsync(client, titleId);
        Assert.Equal(timestamp, before.LastModified);
        Assert.Equal(timestamp.Offset, before.LastModified!.Value.Offset);

        var patron = await TitleTestKohaChecks.CreatePatronAsync(client, patrons);
        var loan = await host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(patron.ToString(CultureInfo.InvariantCulture), barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(loan.IsSuccess, $"Expected a loan, got {loan.Error?.Definition.Code}.");
        var today = DateOnly.FromDateTime(loan.Value.CheckoutDate.DateTime);

        // Rules 1 to 3 while the copy is lent.
        var lent = await GetTitleAsync(host, titleId);
        AssertCopy(lent, ["checked_out"], 1, today);
        Assert.Equal((1, (DateOnly?)today), (lent.CheckoutCount, lent.LastCheckout));

        // Rule 5: Koha embeds the loan's patron in the same answer, and the borrower is that patron, named as in a return.
        var (cardNumber, name) = await PatronAsync(client, patron);
        Assert.Equal(
            new ReturnPersonResponse(patron.ToString(CultureInfo.InvariantCulture), cardNumber, name),
            Assert.Single(lent.Copies).Borrower);

        // The titles list reads the same counts from the embedded items, and the same timestamp (brief 010, step 4).
        var found = await host.Resolve<SearchTitlesUseCase>()
            .ExecuteAsync(new SearchTitlesRequest(unique, 1, 20), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(found.IsSuccess, found.Error?.Definition.Code);
        var entry = Assert.Single(found.Value.Titles);
        Assert.Equal((titleId, 1, 1, (DateOnly?)today), (entry.Id, entry.CopyCount, entry.CheckoutCount, entry.LastCheckout));
        Assert.Equal(timestamp, entry.LastModified);
        Assert.Equal(timestamp.Offset, entry.LastModified!.Value.Offset);

        await returns.ReturnAsync(copyId);

        // After the return: "available" again, and the checkout still counts.
        var returned = await GetTitleAsync(host, titleId);
        AssertCopy(returned, ["available"], 1, today);
        Assert.Equal((1, (DateOnly?)today), (returned.CheckoutCount, returned.LastCheckout));
        Assert.Null(Assert.Single(returned.Copies).Borrower);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static void AssertCopy(TitleResponse title, string[] status, int checkoutCount, DateOnly? lastCheckout)
    {
        var copy = Assert.Single(title.Copies);
        Assert.Equal(status, copy.Status);
        Assert.Equal((checkoutCount, lastCheckout), (copy.CheckoutCount, copy.LastCheckout));
    }

    private static async Task<TitleResponse> GetTitleAsync(TestKohaHost host, string titleId)
    {
        var result = await host.Resolve<GetTitleUseCase>()
            .ExecuteAsync(new GetTitleRequest(titleId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the title, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    /// <summary>
    /// The patron's <c>cardnumber</c>, which Koha may have generated, and the name as a return builds it from
    /// <c>firstname</c> and <c>surname</c>, read from Koha without the application.
    /// </summary>
    private static async Task<(string? CardNumber, string Name)> PatronAsync(HttpClient client, int patronId)
    {
        using var response = await client.GetAsync($"patrons/{patronId}", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var record = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        string? Text(string name) =>
            record.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        return (Text("cardnumber"), $"{Text("firstname")} {Text("surname")}");
    }

    /// <summary>Koha's own <c>timestamp</c> of the title, read as JSON without the application, with its offset.</summary>
    private static async Task<DateTimeOffset> TimestampAsync(HttpClient client, string titleId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"biblios/{titleId}");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var text = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("timestamp").GetString();
        return DateTimeOffset.ParseExact(text!, "yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
    }
}
