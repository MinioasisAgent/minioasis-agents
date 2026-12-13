using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Errors;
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
/// The five checks of brief 013, part 3, and the title check of brief 032, against the test Koha (TS-013). They run the use cases of Application with
/// the Koha integration, as Api does. Each check creates its own titles, copies, and patron, returns what it checked out, and
/// deletes them all. They need the item type <c>TEST</c>, the value <c>chi</c> and one other language of the category
/// <c>LANG</c>, and the patron type <c>FREE</c> (<c>koha-config.md</c>), and skip themselves when the five
/// MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class TitleTestKohaChecks
{
    /// <summary>The one item type of the test Koha (<c>koha-config.md</c>).</summary>
    private const string MaterialType = "TEST";

    /// <summary>The patron type with no enrolment fee that the test Koha keeps for the checks (<c>koha-config.md</c>).</summary>
    private const string PatronType = "FREE";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rules_013_7_and_8_every_field_comes_back_unchanged_chinese_included()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var vendors = new TestKohaVendors(client);
        var unique = TestKohaTitles.UniqueBarcode();

        // Brief 032, rule 3: the publisher is the number of an entry of the publisher list.
        var publisher = $"聯經出版公司 {unique}";
        var publisherId = await vendors.CreateAsync(publisher, "Publisher");

        var added = await AddTitleAsync(host, titles, new AddTitleRequest
        {
            Title = SubmittedField.Of($" 光之書：測試 {unique} "),
            MaterialTypeId = SubmittedField.Of(MaterialType),
            Isbn = SubmittedField.Of("957-08-1234-x"),
            NoIsbn = false,
            ClassMark = SubmittedField.Of("851.486"),
            Author = SubmittedField.Of("羅智成"),
            PublisherId = SubmittedField.Of(publisherId),
            Subject = SubmittedField.Of("現代詩"),
            LanguageIds = SubmittedTextList.Of(["chi"]),
            Binding = SubmittedField.Of("thread-bound"),
        });

        var title = await GetTitleAsync(host, added);
        Assert.Equal(
            (added, $"光之書：測試 {unique}", MaterialType, "957081234X", "851.486", "羅智成", "現代詩", "thread-bound"),
            (title.Id, title.Title, title.MaterialType?.Id, title.Isbn, title.ClassMark, title.Author, title.Subject, title.Binding));
        Assert.Equal(new ListValueResponse(publisherId, publisher, InList: true), title.Publisher);
        Assert.Equal([new LanguageResponse("chi", "Chinese")], title.Languages);
        Assert.Empty(title.Copies);

        // The titles list finds the new title by its unique part, with the ISBN as it was stored (brief 010).
        var found = await host.Resolve<ISearchTitlesUseCase>()
            .ExecuteAsync(new SearchTitlesRequest(unique, 1, 20), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(found.IsSuccess, found.Error?.Definition.Code);
        var entry = Assert.Single(found.Value.Titles);
        Assert.Equal((added, title.Title, "羅智成", "957081234X", 0), (entry.Id, entry.Title, entry.Author, entry.Isbn, entry.CopyCount));
    }

    [Fact]
    public async Task Brief_032_a_title_with_a_publisher_a_series_two_tags_two_languages_and_no_isbn_is_read_back_in_order_without_020()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var vendors = new TestKohaVendors(client);
        var unique = TestKohaTitles.UniqueBarcode();
        var publisher = $"MOV 聯經 {unique}";
        var series = $"MOV 現代詩叢 {unique}";
        var firstTag = $"MOV Poetry {unique}";
        var secondTag = $"MOV 拼音 {unique}";
        var publisherId = await vendors.CreateAsync(publisher, "Publisher");
        var seriesId = await vendors.CreateAsync(series, "Series");
        var firstTagId = await vendors.CreateAsync(firstTag, "Tag");
        var secondTagId = await vendors.CreateAsync(secondTag, "Tag");

        // Two languages of the test Koha, in an order other than the list's, so that the order chosen shows.
        var listed = await host.Resolve<IListLanguagesUseCase>().ExecuteAsync(Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.True(listed.IsSuccess, listed.Error?.Definition.Code);
        Assert.True(listed.Value.Count >= 2, "The check needs two languages in the category LANG of the test Koha.");
        LanguageResponse[] languages = [listed.Value[1], listed.Value[0]];

        var added = await AddTitleAsync(host, titles, new AddTitleRequest
        {
            Title = SubmittedField.Of($"Minioasis test Koha check of brief 032, {unique}"),
            MaterialTypeId = SubmittedField.Of(MaterialType),
            Isbn = SubmittedField.Of("9789570812345"),
            NoIsbn = true,
            PublisherId = SubmittedField.Of(publisherId),
            SeriesId = SubmittedField.Of(seriesId),
            LanguageIds = SubmittedTextList.Of([.. languages.Select(language => language.Id)]),
            TagIds = SubmittedTextList.Of([secondTagId, firstTagId]),
        });

        var title = await GetTitleAsync(host, added);
        Assert.Null(title.Isbn);
        Assert.Equal(new ListValueResponse(publisherId, publisher, InList: true), title.Publisher);
        Assert.Equal(new ListValueResponse(seriesId, series, InList: true), title.Series);
        Assert.Equal(
            [new ListValueResponse(secondTagId, secondTag, InList: true), new ListValueResponse(firstTagId, firstTag, InList: true)],
            title.Tags);
        Assert.Equal(languages, title.Languages);

        // Koha's record holds the numbers in the places of part 3, and no 020 (rule 1; decision 6).
        var record = await titles.RecordAsync(added);
        var tags = record.GetProperty("fields").EnumerateArray().Select(field => field.EnumerateObject().First().Name).ToList();
        Assert.DoesNotContain("020", tags);
        Assert.Equal(1, tags.Count(tag => tag == "041"));
        Assert.Equal(2, tags.Count(tag => tag == "690"));
    }

    [Fact]
    public async Task Rules_013_6_and_10_a_barcode_that_another_copy_has_is_refused_and_koha_holds_no_second_copy()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var first = await AddTitleAsync(host, titles, Minimal("first"));
        var second = await AddTitleAsync(host, titles, Minimal("second"));
        var barcode = TestKohaTitles.UniqueBarcode();

        var copy = await AddCopyAsync(host, first, barcode, "851.486 8563:2");
        Assert.True(copy.IsSuccess, copy.Error?.Definition.Code);
        Assert.Equal((barcode, "851.486 8563:2"), (copy.Value.Barcode, copy.Value.ShelfMark));

        AssertError(await AddCopyAsync(host, first, barcode), TitleErrorDefinitions.BarcodeInUse);
        AssertError(await AddCopyAsync(host, second, barcode), TitleErrorDefinitions.BarcodeInUse);

        Assert.Single(await titles.ItemsAsync(first));
        Assert.Empty(await titles.ItemsAsync(second));
        var read = await GetTitleAsync(host, first);
        var stored = Assert.Single(read.Copies);
        Assert.Equal((copy.Value.Id, barcode, "851.486 8563:2", null), (stored.Id, stored.Barcode, stored.ShelfMark, stored.Source));
    }

    [Fact]
    public async Task Part_013_4_a_copy_sent_without_an_item_type_takes_the_titles_material_type_and_the_library()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var title = await AddTitleAsync(host, titles, Minimal("item type"));

        var copy = await AddCopyAsync(host, title, TestKohaTitles.UniqueBarcode());
        Assert.True(copy.IsSuccess, copy.Error?.Definition.Code);
        Assert.Null(copy.Value.ShelfMark);

        var item = Assert.Single(await titles.ItemsAsync(title));
        Assert.Equal(MaterialType, item.GetProperty("item_type_id").GetString());
        Assert.Equal(MaterialType, item.GetProperty("effective_item_type_id").GetString());
        Assert.Equal(TestKohaHost.LibraryId, item.GetProperty("home_library_id").GetString());
        Assert.Equal(TestKohaHost.LibraryId, item.GetProperty("holding_library_id").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("callnumber").ValueKind);
    }

    [Fact]
    public async Task Rule_013_10_a_copy_for_a_title_that_koha_does_not_have_is_not_found()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        var absent = int.MaxValue.ToString(CultureInfo.InvariantCulture);

        AssertError(await AddCopyAsync(host, absent, TestKohaTitles.UniqueBarcode()), TitleErrorDefinitions.NotFound);
        AssertError(
            await host.Resolve<IGetTitleUseCase>().ExecuteAsync(new GetTitleRequest(absent), Cancellation).WaitAsync(CheckLimit, Cancellation),
            TitleErrorDefinitions.NotFound);
    }

    [Fact]
    public async Task A_copy_added_by_add_copy_can_be_checked_out()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var patrons = new TestKohaPatrons(client);
        await using var returns = new TestKohaReturns(client);
        var title = await AddTitleAsync(host, titles, Minimal("loan"));
        var barcode = TestKohaTitles.UniqueBarcode();
        var copy = await AddCopyAsync(host, title, barcode);
        Assert.True(copy.IsSuccess, copy.Error?.Definition.Code);
        var copyId = int.Parse(copy.Value.Id, CultureInfo.InvariantCulture);
        returns.CheckedOut(copyId);
        var patron = await CreatePatronAsync(client, patrons);

        var checkedOut = await host.Resolve<ICheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(patron.ToString(CultureInfo.InvariantCulture), barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(checkedOut.IsSuccess, $"Expected a loan, got {checkedOut.Error?.Definition.Code}.");
        Assert.Equal((copy.Value.Id, title, barcode), (checkedOut.Value.ItemId, checkedOut.Value.BibliographicRecordId, checkedOut.Value.Barcode));
        await returns.ReturnAsync(copyId);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static AddTitleRequest Minimal(string name) => new()
    {
        Title = SubmittedField.Of($"Minioasis test Koha check of brief 013, {name}, {TestKohaTitles.UniqueBarcode()}"),
        MaterialTypeId = SubmittedField.Of(MaterialType),
        NoIsbn = true,
    };

    private static async Task<string> AddTitleAsync(TestKohaHost host, TestKohaTitles titles, AddTitleRequest request)
    {
        var result = await host.Resolve<IAddTitleUseCase>().ExecuteAsync(request, Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected a title, got {result.Error?.Definition.Code}.");
        titles.Created(result.Value.Id);
        return result.Value.Id;
    }

    private static async Task<TitleResponse> GetTitleAsync(TestKohaHost host, string titleId)
    {
        var result = await host.Resolve<IGetTitleUseCase>()
            .ExecuteAsync(new GetTitleRequest(titleId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the title, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static Task<ApplicationResult<CopyCreatedResponse>> AddCopyAsync(TestKohaHost host, string titleId, string barcode, string? shelfMark = null) =>
        host.Resolve<IAddCopyUseCase>()
            .ExecuteAsync(
                new AddCopyRequest(titleId)
                {
                    Barcode = SubmittedField.Of(barcode),
                    ShelfMark = shelfMark is null ? SubmittedField.Absent : SubmittedField.Of(shelfMark),
                },
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static void AssertError<TResponse>(ApplicationResult<TResponse> result, ApplicationErrorDefinition expected)
        where TResponse : class =>
        Assert.True(
            !result.IsSuccess && ReferenceEquals(expected, result.Error.Definition),
            $"Expected {expected.Code}, got {(result.IsSuccess ? "success" : result.Error.Definition.Code)}.");

    /// <summary>Creates a patron of the patron type <see cref="PatronType"/> with <c>addPatron</c>, and records it for the clean-up.</summary>
    internal static async Task<int> CreatePatronAsync(HttpClient client, TestKohaPatrons patrons)
    {
        var body = new
        {
            firstname = "Title",
            surname = $"MOTITLE{TestKohaPatrons.Unique()}",
            category_id = PatronType,
            library_id = TestKohaHost.LibraryId,
            expiry_date = "2099-12-31",
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return patronId;
    }
}
