using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using System.Globalization;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The five checks of brief 014, part 3, the first of them with the check of brief 032, rule 7, and one of brief 014,
/// rule 2, against the test Koha (TS-013). They run the use cases of Application with the Koha integration, as Api does. Each check creates its own titles, copies, and patron, returns what it checked out, and
/// deletes them all. They need the item type <c>TEST</c> and the patron type
/// <c>FREE</c> (<c>koha-config.md</c>), and skip themselves when the five
/// MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class TitleEditTestKohaChecks
{
    /// <summary>The one item type of the test Koha (<c>koha-config.md</c>).</summary>
    private const string MaterialType = "TEST";

    /// <summary>
    /// An item type that the test Koha does not hold. A record from the data migration may hold such a value, and Koha
    /// accepts it on a record and on an item (brief 013, rule 5).
    /// </summary>
    private const string RetiredMaterialType = "MOOLD";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rule_3_an_edit_keeps_every_unmanaged_field_and_each_managed_field_holds_the_new_value_or_is_gone()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var unique = TestKohaTitles.UniqueBarcode();
        var titleId = await titles.CreateRecordAsync($$$"""
            [
              {"020":{"ind1":" ","ind2":" ","subfields":[{"a":"9789570812343"},{"q":"paperback"}]}},
              {"041":{"ind1":" ","ind2":" ","subfields":[{"a":"chi"}]}},
              {"084":{"ind1":" ","ind2":" ","subfields":[{"a":"851.486"},{"2":"ncsclt"}]}},
              {"100":{"ind1":"1","ind2":" ","subfields":[{"a":"羅智成"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Minioasis test Koha check of brief 014 {{{unique}}}"},{"b":"詩集"}]}},
              {"264":{"ind1":" ","ind2":"1","subfields":[{"b":"聯經"}]}},
              {"500":{"ind1":" ","ind2":" ","subfields":[{"a":"A note that Minioasis does not manage."}]}},
              {"653":{"ind1":" ","ind2":" ","subfields":[{"a":"現代詩"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"{{{MaterialType}}}"}]}}
            ]
            """);

        var updated = await UpdateTitleAsync(host, titleId, new AddTitleRequest
        {
            Title = $"光之書：新版 {unique}",
            MaterialTypeId = MaterialType,
            Isbn = "957-08-1246-x",
            NoIsbn = false,
            NoAuthor = false,
            Author = "羅智成 編",
            Subject = "詩",
            LanguageIds = ["eng"],
        });
        Assert.True(updated.IsSuccess, updated.Error?.Definition.Code);

        var record = await titles.RecordAsync(titleId);
        Assert.Equal("詩集", Subfield(record, "245", "b"));
        Assert.Equal("A note that Minioasis does not manage.", Subfield(record, "500", "a"));
        Assert.Equal(
            ($"光之書：新版 {unique}", "957081246X", null, "eng", null, null, "羅智成 編", null, "詩", MaterialType),
            (Subfield(record, "245", "a"), Subfield(record, "020", "a"), Subfield(record, "020", "q"), Subfield(record, "041", "a"),
                Subfield(record, "084", "a"), Subfield(record, "084", "2"), Subfield(record, "100", "a"), Subfield(record, "264", "b"),
                Subfield(record, "653", "a"), Subfield(record, "942", "c")));
        Assert.Empty(Fields(record, "084"));
        Assert.Empty(Fields(record, "264"));

        var title = await GetTitleAsync(host, titleId);
        Assert.Equal(
            ($"光之書：新版 {unique}", "957081246X", null, "羅智成 編", null, "詩", "eng", null),
            (title.Title, title.Isbn, title.ClassMark, title.Author, title.Publisher, title.Subject, Assert.Single(title.Languages).Id, title.Binding));

        // Brief 032, rule 7: an edit marked as having no author removes it, whatever the author holds.
        var withoutAuthor = await UpdateTitleAsync(host, titleId, new AddTitleRequest
        {
            Title = $"光之書：新版 {unique}",
            MaterialTypeId = MaterialType,
            Isbn = "957-08-1246-x",
            NoIsbn = false,
            NoAuthor = true,
            Author = "羅智成 編",
            LanguageIds = ["eng"],
        });
        Assert.True(withoutAuthor.IsSuccess, withoutAuthor.Error?.Definition.Code);
        Assert.Empty(Fields(await titles.RecordAsync(titleId), "100"));
        Assert.Null((await GetTitleAsync(host, titleId)).Author);
    }

    [Fact]
    public async Task Rule_2_koha_keeps_an_unchanged_isbn_and_issn_that_are_not_valid_as_the_record_held_them()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var unique = TestKohaTitles.UniqueBarcode();
        var titleId = await titles.CreateRecordAsync($$$"""
            [
              {"020":{"ind1":" ","ind2":" ","subfields":[{"a":"978-957-08-1234-5"}]}},
              {"022":{"ind1":" ","ind2":" ","subfields":[{"a":"03764584"}]}},
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Minioasis test Koha check of brief 014, rule 2, {{{unique}}}"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"{{{MaterialType}}}"}]}}
            ]
            """);
        var held = await GetTitleAsync(host, titleId);

        var updated = await UpdateTitleAsync(host, titleId, new AddTitleRequest
        {
            Title = $"光之書：新版 {unique}",
            MaterialTypeId = MaterialType,
            Isbn = held.Isbn,
            NoIsbn = false,
            NoAuthor = true,
            LanguageIds = ["chi"],
            Issn = held.Issn,
        });

        Assert.True(updated.IsSuccess, updated.Error?.Definition.Code);
        var record = await titles.RecordAsync(titleId);
        Assert.Equal(
            ($"光之書：新版 {unique}", "978-957-08-1234-5", "03764584"),
            (Subfield(record, "245", "a"), Subfield(record, "020", "a"), Subfield(record, "022", "a")));
    }

    [Fact]
    public async Task Rule_4_after_a_change_of_material_type_every_copy_has_the_new_item_type()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var unique = TestKohaTitles.UniqueBarcode();
        var titleId = await titles.CreateRecordAsync($$$"""
            [
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Minioasis test Koha check of brief 014, item types, {{{unique}}}"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"{{{RetiredMaterialType}}}"}]}}
            ]
            """);
        await titles.CreateItemAsync(titleId, RetiredMaterialType);
        await titles.CreateItemAsync(titleId, RetiredMaterialType);
        await titles.CreateItemAsync(titleId, MaterialType);

        var updated = await UpdateTitleAsync(host, titleId, new AddTitleRequest
        {
            Title = $"Minioasis test Koha check of brief 014, item types, {unique}",
            MaterialTypeId = MaterialType,
            NoIsbn = true,
            NoAuthor = true,
            LanguageIds = ["chi"],
        });

        Assert.True(updated.IsSuccess, updated.Error?.Definition.Code);
        Assert.Equal(MaterialType, Subfield(await titles.RecordAsync(titleId), "942", "c"));
        var items = await titles.ItemsAsync(titleId);
        Assert.Equal(3, items.Count);
        Assert.All(items, item => Assert.Equal(MaterialType, item.GetProperty("item_type_id").GetString()));
    }

    [Fact]
    public async Task Rule_5_an_edit_of_a_copy_keeps_its_item_type_and_library_and_another_copys_barcode_is_refused()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var titleId = await AddTitleAsync(host, titles, "copies");
        var otherTitleId = await AddTitleAsync(host, titles, "other");
        var first = await AddCopyAsync(host, titleId, TestKohaTitles.UniqueBarcode(), "851.486 8563:1");
        var secondBarcode = TestKohaTitles.UniqueBarcode();
        await AddCopyAsync(host, titleId, secondBarcode);
        var newBarcode = TestKohaTitles.UniqueBarcode();

        var updated = await UpdateCopyAsync(host, titleId, first.Id, newBarcode, shelfMark: "");
        Assert.True(updated.IsSuccess, updated.Error?.Definition.Code);

        var item = (await titles.ItemsAsync(titleId)).Single(item => item.GetProperty("item_id").GetInt32().ToString(CultureInfo.InvariantCulture) == first.Id);
        Assert.Equal(newBarcode, item.GetProperty("external_id").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("callnumber").ValueKind);
        Assert.Equal(MaterialType, item.GetProperty("item_type_id").GetString());
        Assert.Equal(TestKohaHost.LibraryId, item.GetProperty("home_library_id").GetString());
        Assert.Equal(TestKohaHost.LibraryId, item.GetProperty("holding_library_id").GetString());

        AssertError(await UpdateCopyAsync(host, titleId, first.Id, secondBarcode), TitleErrorDefinitions.BarcodeInUse);
        AssertError(await UpdateCopyAsync(host, otherTitleId, first.Id, TestKohaTitles.UniqueBarcode()), TitleErrorDefinitions.CopyNotFound);
        var copies = (await GetTitleAsync(host, titleId)).Copies;
        Assert.Equal(newBarcode, copies.Single(copy => copy.Id == first.Id).Barcode);
    }

    [Fact]
    public async Task Rule_6_a_copy_on_loan_is_refused_and_remains_and_is_removed_once_returned()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var patrons = new TestKohaPatrons(client);
        await using var returns = new TestKohaReturns(client);
        var titleId = await AddTitleAsync(host, titles, "loan");
        var otherTitleId = await AddTitleAsync(host, titles, "other");
        var barcode = TestKohaTitles.UniqueBarcode();
        var copy = await AddCopyAsync(host, titleId, barcode);
        returns.CheckedOut(int.Parse(copy.Id, CultureInfo.InvariantCulture));
        var patron = await TitleTestKohaChecks.CreatePatronAsync(client, patrons);
        var checkedOut = await host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(patron.ToString(CultureInfo.InvariantCulture), barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(checkedOut.IsSuccess, checkedOut.Error?.Definition.Code);

        AssertError(await DeleteCopyAsync(host, titleId, copy.Id), TitleErrorDefinitions.CopyOnLoan);
        Assert.Single(await titles.ItemsAsync(titleId));

        await returns.ReturnAsync(int.Parse(copy.Id, CultureInfo.InvariantCulture));
        AssertError(await DeleteCopyAsync(host, otherTitleId, copy.Id), TitleErrorDefinitions.CopyNotFound);
        var deleted = await DeleteCopyAsync(host, titleId, copy.Id);
        Assert.True(deleted.IsSuccess, deleted.Error?.Definition.Code);
        Assert.Empty(await titles.ItemsAsync(titleId));
        AssertError(await DeleteCopyAsync(host, titleId, copy.Id), TitleErrorDefinitions.CopyNotFound);
    }

    [Fact]
    public async Task Rule_7_a_title_with_a_copy_is_refused_and_without_copies_it_is_removed()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var titleId = await AddTitleAsync(host, titles, "removal");
        var copy = await AddCopyAsync(host, titleId, TestKohaTitles.UniqueBarcode());

        AssertError(await DeleteTitleAsync(host, titleId), TitleErrorDefinitions.HasCopies);
        Assert.Equal([copy.Id], (await GetTitleAsync(host, titleId)).Copies.Select(remaining => remaining.Id));

        var copyDeleted = await DeleteCopyAsync(host, titleId, copy.Id);
        Assert.True(copyDeleted.IsSuccess, copyDeleted.Error?.Definition.Code);
        var deleted = await DeleteTitleAsync(host, titleId);
        Assert.True(deleted.IsSuccess, deleted.Error?.Definition.Code);
        titles.Deleted(titleId);

        AssertError(
            await host.Resolve<GetTitleUseCase>().ExecuteAsync(new GetTitleRequest(titleId), Cancellation).WaitAsync(CheckLimit, Cancellation),
            TitleErrorDefinitions.NotFound);
        AssertError(await DeleteTitleAsync(host, titleId), TitleErrorDefinitions.NotFound);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>The fields with <paramref name="tag"/> in a MARC-in-JSON record, in order.</summary>
    private static IReadOnlyList<JsonElement> Fields(JsonElement record, string tag) =>
        [.. record.GetProperty("fields").EnumerateArray()
            .Where(field => field.TryGetProperty(tag, out _))
            .Select(field => field.GetProperty(tag))];

    /// <summary>The first subfield <paramref name="code"/> of a field with <paramref name="tag"/>, or null.</summary>
    private static string? Subfield(JsonElement record, string tag, string code) =>
        Fields(record, tag)
            .SelectMany(field => field.GetProperty("subfields").EnumerateArray())
            .Where(subfield => subfield.TryGetProperty(code, out _))
            .Select(subfield => subfield.GetProperty(code).GetString())
            .FirstOrDefault();

    private static async Task<string> AddTitleAsync(TestKohaHost host, TestKohaTitles titles, string name)
    {
        var result = await host.Resolve<AddTitleUseCase>()
            .ExecuteAsync(
                new AddTitleRequest
                {
                    Title = $"Minioasis test Koha check of brief 014, {name}, {TestKohaTitles.UniqueBarcode()}",
                    MaterialTypeId = MaterialType,
                    NoIsbn = true,
                    NoAuthor = true,
                    LanguageIds = ["chi"],
                },
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected a title, got {result.Error?.Definition.Code}.");
        titles.Created(result.Value.Id);
        return result.Value.Id;
    }

    private static async Task<CopyCreatedResponse> AddCopyAsync(TestKohaHost host, string titleId, string barcode, string? shelfMark = null)
    {
        var result = await host.Resolve<AddCopyUseCase>()
            .ExecuteAsync(
                new AddCopyRequest(titleId)
                {
                    Barcode = barcode,
                    ShelfMark = shelfMark is null ? null : shelfMark,
                },
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected a copy, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static async Task<TitleResponse> GetTitleAsync(TestKohaHost host, string titleId)
    {
        var result = await host.Resolve<GetTitleUseCase>()
            .ExecuteAsync(new GetTitleRequest(titleId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the title, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static Task<ApplicationResult<TitleChangedResponse>> UpdateTitleAsync(TestKohaHost host, string titleId, AddTitleRequest fields) =>
        host.Resolve<UpdateTitleUseCase>()
            .ExecuteAsync(new UpdateTitleRequest(titleId, fields), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static Task<ApplicationResult<TitleChangedResponse>> DeleteTitleAsync(TestKohaHost host, string titleId) =>
        host.Resolve<DeleteTitleUseCase>()
            .ExecuteAsync(new DeleteTitleRequest(titleId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static Task<ApplicationResult<CopyChangedResponse>> UpdateCopyAsync(
        TestKohaHost host,
        string titleId,
        string copyId,
        string barcode,
        string? shelfMark = null) =>
        host.Resolve<UpdateCopyUseCase>()
            .ExecuteAsync(
                new UpdateCopyRequest(copyId, new AddCopyRequest(titleId)
                {
                    Barcode = barcode,
                    ShelfMark = shelfMark is null ? null : shelfMark,
                }),
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static Task<ApplicationResult<CopyChangedResponse>> DeleteCopyAsync(TestKohaHost host, string titleId, string copyId) =>
        host.Resolve<DeleteCopyUseCase>()
            .ExecuteAsync(new DeleteCopyRequest(titleId, copyId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static void AssertError<TResponse>(ApplicationResult<TResponse> result, ApplicationErrorDefinition expected)
        where TResponse : class =>
        Assert.True(
            !result.IsSuccess && ReferenceEquals(expected, result.Error.Definition),
            $"Expected {expected.Code}, got {(result.IsSuccess ? "success" : result.Error.Definition.Code)}.");
}
