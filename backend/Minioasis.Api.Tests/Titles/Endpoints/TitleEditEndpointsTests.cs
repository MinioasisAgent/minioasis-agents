using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Api.Tests.Shared;
using Minioasis.Api.Tests.Shared.TestDoubles;
using Minioasis.Api.Tests.Titles.TestDoubles;
using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.Items.Abstractions;
using Minioasis.Application.Shared.Files;
using Minioasis.Application.Shared.Images;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using System.Net;
using System.Text;
using Xunit;

namespace Minioasis.Api.Tests.Titles.Endpoints;

/// <summary>
/// The four routes of brief 014 and the two of brief 031 through the real endpoints, mapper, and use cases, with only the gateways replaced
/// (TS-005).
/// </summary>
public sealed class TitleEditEndpointsTests
{
    private const string Title = """
        { "title": " 光之書 ", "materialTypeId": "BK", "isbn": "978-957-08-1234-3", "noIsbn": false, "issn": "03764583",
          "noAuthor": false, "author": "羅智成", "languageIds": ["chi"], "binding": "paperback" }
        """;

    [Fact]
    public async Task Edits_a_title_answers_204_without_a_body_and_the_route_value_and_the_body_reach_koha()
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Put, "/api/v1/titles/42", Title);

        await AssertNoContentAsync(response);
        Assert.Equal(
            ["readTitleRecord 42", "updateTitle 42", "listCopyMaterialTypes 42", "setCopyMaterialType 42 17 BK"],
            host.Edit.Calls);
        Assert.Equal(
            ("光之書", "9789570812343", "0376-4583", "羅智成", "paperback"),
            (host.Edit.SentTitle!.Title, host.Edit.SentTitle.Isbn, host.Edit.SentTitle.Issn, host.Edit.SentTitle.Author, host.Edit.SentTitle.Binding));
    }

    [Theory]
    [InlineData("""{"title":" ","materialTypeId":"BK","noIsbn":true,"noAuthor":true,"languageIds":["chi"]}""", "titles.invalid_title", "Invalid title", "The title must have from 1 to 255 characters.")]
    [InlineData("""{"title":"x","materialTypeId":"BK","noIsbn":false,"noAuthor":true,"languageIds":["chi"]}""", "titles.isbn_required", "ISBN required", "Type the ISBN, or tick \"This book has no ISBN\".")]
    [InlineData("""{"title":"x","materialTypeId":"BK","noIsbn":true,"noAuthor":false,"languageIds":["chi"]}""", "titles.author_required", "Author required", "Type the author, or tick \"This title has no author\".")]
    [InlineData("""{"title":"x","materialTypeId":"BK","noAuthor":true,"languageIds":["chi"]}""", "invalid_request", "Invalid request", "The request is not in the form that Minioasis expects.")]
    [InlineData("""{"title":"x","materialTypeId":"BK","noIsbn":true,"languageIds":["chi"]}""", "invalid_request", "Invalid request", "The request is not in the form that Minioasis expects.")]
    public async Task Rule_2_an_invalid_body_answers_400_with_its_text_without_calling_koha(string body, string code, string title, string detail)
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Put, "/api/v1/titles/42", body);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, title, detail);
        Assert.Empty(host.Calls);
    }

    [Theory]
    [InlineData("""{"title":"x","materialTypeId":"BK","noIsbn":false,"noAuthor":true,"languageIds":["chi"],"isbn":"12"}""", "titles.invalid_isbn", "Invalid ISBN", "The ISBN is not valid. Check each digit against the book.")]
    [InlineData("""{"title":"x","materialTypeId":"BK","noIsbn":true,"noAuthor":true,"languageIds":["chi"],"issn":"0376-458Y"}""", "titles.invalid_issn", "Invalid ISSN", "The ISSN is not valid. Check each digit against the magazine.")]
    [InlineData("""{"title":"x","materialTypeId":"BK","noIsbn":true,"noAuthor":true}""", "titles.invalid_language", "Invalid language", "Choose a language from the list.")]
    public async Task Rule_2_an_isbn_an_issn_or_languages_that_are_not_valid_and_not_held_answers_400_with_its_text_without_a_write(string body, string code, string title, string detail)
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Put, "/api/v1/titles/42", body);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, title, detail);
        Assert.Equal(["readTitleRecord 42"], host.Edit.Calls);
    }

    [Fact]
    public async Task Edit_of_a_title_that_koha_does_not_have_answers_404_with_its_number()
    {
        var host = new Gateways();
        host.Edit.TitleRecord = null;
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Put, "/api/v1/titles/42", Title);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.NotFound, "titles.not_found", "Title not found", "No title was found with identifier 42.");
    }

    [Fact]
    public async Task Removes_a_title_answers_204_and_deletes_its_cover()
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Delete, "/api/v1/titles/42");

        await AssertNoContentAsync(response);
        Assert.Equal(["deleteTitle 42"], host.Edit.Calls);
        Assert.Equal(["delete standard 42", "delete thumbnail 42"], host.Covers.Calls);
    }

    [Fact]
    public async Task Rule_7_a_failure_of_the_storage_still_answers_204()
    {
        var host = new Gateways();
        host.Covers.WriteOutcome = FileWriteOutcome.Unavailable;
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Delete, "/api/v1/titles/42");

        await AssertNoContentAsync(response);
    }

    [Theory]
    [InlineData(DeleteTitleOutcome.HasCopies, HttpStatusCode.Conflict, "titles.has_copies", "Title has copies", "Remove its copies first.")]
    [InlineData(DeleteTitleOutcome.NotFound, HttpStatusCode.NotFound, "titles.not_found", "Title not found", "No title was found with identifier 42.")]
    public async Task Rule_7_a_refused_removal_of_a_title_answers_with_its_text(
        DeleteTitleOutcome outcome,
        HttpStatusCode status,
        string code,
        string title,
        string detail)
    {
        var host = new Gateways();
        host.Edit.DeleteTitleResult = outcome;
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Delete, "/api/v1/titles/42");

        await ProblemAssert.HasShapeAsync(response, status, code, title, detail);
        Assert.Empty(host.Covers.Calls);
    }

    [Fact]
    public async Task Edits_a_copy_answers_204_and_both_route_values_and_the_body_reach_koha()
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Put, "/api/v1/titles/42/copies/17", """{"barcode":" B2 ","shelfMark":""}""");

        await AssertNoContentAsync(response);
        Assert.Equal(["updateCopy 42 17"], host.Edit.Calls);
        Assert.Equal(("B2", null, null), (host.Edit.SentCopy!.Barcode, host.Edit.SentCopy.ShelfMark, host.Edit.SentCopy.SourceId));
    }

    [Fact]
    public async Task Rule_032_3_an_edit_of_a_copy_with_another_source_reads_the_copy_and_the_entry_and_sends_the_number()
    {
        var host = new Gateways();
        host.Edit.CopySource = new CopySource("Old Shop");
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Put, "/api/v1/titles/42/copies/17", """{"barcode":"B2","sourceId":"8"}""");

        await AssertNoContentAsync(response);
        Assert.Equal(["readCopySource 42 17", "updateCopy 42 17"], host.Edit.Calls);
        Assert.Equal(["readEntries 8"], host.Lists.Calls);
        Assert.Equal("8", host.Edit.SentCopy!.SourceId);
    }

    [Theory]
    [InlineData("""{"publisherId":"8"}""", "titles.invalid_publisher", "Invalid publisher", "Choose a publisher from the list.")]
    [InlineData("""{"seriesId":"Unknown"}""", "titles.invalid_series", "Invalid series", "Choose a series from the list.")]
    [InlineData("""{"tagIds":["40","31"]}""", "titles.invalid_tag", "Invalid tag", "Choose each tag from the list, once.")]
    public async Task Rule_032_3_an_edit_of_a_title_with_a_value_that_is_not_an_entry_answers_400_with_its_text(
        string values,
        string code,
        string title,
        string detail)
    {
        var host = new Gateways();
        await using var factory = HostWith(host);
        var body = """{"title":"x","materialTypeId":"BK","noIsbn":true,"noAuthor":true,"languageIds":["chi"],""" + values[1..];

        using var response = await SendAsync(factory, HttpMethod.Put, "/api/v1/titles/42", body);

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, title, detail);
        Assert.DoesNotContain(host.Edit.Calls, call => call.StartsWith("updateTitle", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(UpdateCopyOutcome.BarcodeInUse, HttpStatusCode.Conflict, "titles.barcode_in_use", "Barcode already in use", "Another copy already has the barcode B2.")]
    [InlineData(UpdateCopyOutcome.CopyNotFound, HttpStatusCode.NotFound, "titles.copy_not_found", "Copy not found", "No copy was found with identifier 17.")]
    public async Task Rule_5_a_refused_edit_of_a_copy_answers_with_its_text(
        UpdateCopyOutcome outcome,
        HttpStatusCode status,
        string code,
        string title,
        string detail)
    {
        var host = new Gateways();
        host.Edit.UpdateCopyResult = outcome;
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Put, "/api/v1/titles/42/copies/17", """{"barcode":"B2"}""");

        await ProblemAssert.HasShapeAsync(response, status, code, title, detail);
    }

    [Fact]
    public async Task Removes_a_copy_answers_204_after_reading_it()
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Delete, "/api/v1/titles/42/copies/17");

        await AssertNoContentAsync(response);
        Assert.Equal(["getItem 17", "deleteCopy 17"], host.Edit.Calls);
    }

    [Theory]
    [InlineData(DeleteCopyOutcome.OnLoan, "titles.copy_on_loan", "Copy on loan", "This copy is on loan. Check it in first.")]
    [InlineData(DeleteCopyOutcome.Reserved, "titles.copy_reserved", "Copy reserved", "This copy has a reservation. Remove it after the reservation is collected or cancelled.")]
    [InlineData(DeleteCopyOutcome.Refused, "titles.copy_not_removed", "Copy not removed", "This copy could not be removed. Tell the maintainer.")]
    public async Task Rule_6_a_refused_removal_of_a_copy_answers_409_with_its_text(DeleteCopyOutcome outcome, string code, string title, string detail)
    {
        var host = new Gateways();
        host.Edit.DeleteCopyResult = outcome;
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Delete, "/api/v1/titles/42/copies/17");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.Conflict, code, title, detail);
    }

    [Fact]
    public async Task Rule_031_1_an_edit_of_a_copy_with_a_price_sends_it_to_koha()
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Put, "/api/v1/titles/42/copies/17", """{"barcode":"B2","price":45.9}""");

        await AssertNoContentAsync(response);
        Assert.Equal(45.9m, host.Edit.SentCopy!.Price);
    }

    [Fact]
    public async Task Rule_031_1_an_edit_of_a_copy_with_a_null_price_sends_no_price_to_koha()
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Put, "/api/v1/titles/42/copies/17", """{"barcode":"B2","price":null}""");

        await AssertNoContentAsync(response);
        Assert.Equal(["updateCopy 42 17"], host.Edit.Calls);
        Assert.Null(host.Edit.SentCopy!.Price);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("45.905")]
    [InlineData("1000000")]
    [InlineData("-1")]
    public async Task Rule_031_1_an_invalid_price_answers_400_with_its_text_without_calling_koha(string price)
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Put, "/api/v1/titles/42/copies/17", $$"""{"barcode":"B2","price":{{price}}}""");

        await ProblemAssert.HasShapeAsync(
            response,
            HttpStatusCode.BadRequest,
            "titles.invalid_price",
            "Invalid price",
            "The price must be from 0.01 to 999999.99, with at most two decimals.");
        Assert.Empty(host.Calls);
    }

    [Fact]
    public async Task Rule_031_1_a_price_that_is_not_a_number_is_an_invalid_request()
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Put, "/api/v1/titles/42/copies/17", """{"barcode":"B2","price":"45.90"}""");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("invalid_request", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Empty(host.Calls);
    }

    [Fact]
    public async Task Rule_031_2_marks_a_copy_lost_answers_204_and_both_route_values_reach_koha()
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Post, "/api/v1/titles/42/copies/17/lost");

        await AssertNoContentAsync(response);
        Assert.Equal(["readCopyStatus 42 17", "setCopyLost 42 17 lost"], host.Edit.Calls);
    }

    [Fact]
    public async Task Rule_031_3_marks_a_copy_found_answers_204_and_both_route_values_reach_koha()
    {
        var host = new Gateways();
        host.Edit.CopyStatus = ["lost"];
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Delete, "/api/v1/titles/42/copies/17/lost");

        await AssertNoContentAsync(response);
        Assert.Equal(["readCopyStatus 42 17", "setCopyLost 42 17 found"], host.Edit.Calls);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task Rules_031_2_and_3_a_copy_on_loan_answers_409_with_its_text_and_nothing_is_written(string method)
    {
        var host = new Gateways();
        host.Edit.CopyStatus = ["checked_out", "lost"];
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, new HttpMethod(method), "/api/v1/titles/42/copies/17/lost");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.Conflict, "titles.copy_on_loan", "Copy on loan", "This copy is on loan. Check it in first.");
        Assert.Equal(["readCopyStatus 42 17"], host.Edit.Calls);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task Rule_031_4_a_copy_that_the_title_does_not_have_answers_404_with_its_number(string method)
    {
        var host = new Gateways();
        host.Edit.CopyStatus = null;
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, new HttpMethod(method), "/api/v1/titles/42/copies/17/lost");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.NotFound, "titles.copy_not_found", "Copy not found", "No copy was found with identifier 17.");
    }

    [Fact]
    public async Task Rule_044_5_marks_a_damaged_copy_repaired_answers_204_and_both_route_values_reach_koha()
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Delete, "/api/v1/titles/42/copies/17/damaged");

        await AssertNoContentAsync(response);
        Assert.Equal(["isCopyDamaged 42 17", "clearCopyDamaged 42 17"], host.Edit.Calls);
    }

    [Fact]
    public async Task Rule_044_5_a_copy_that_is_not_damaged_answers_204_and_nothing_is_written()
    {
        var host = new Gateways();
        host.Edit.CopyDamaged = false;
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Delete, "/api/v1/titles/42/copies/17/damaged");

        await AssertNoContentAsync(response);
        Assert.Equal(["isCopyDamaged 42 17"], host.Edit.Calls);
    }

    [Fact]
    public async Task Rule_044_a_copy_that_the_title_does_not_have_answers_404_with_its_number()
    {
        var host = new Gateways();
        host.Edit.CopyDamaged = null;
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Delete, "/api/v1/titles/42/copies/17/damaged");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.NotFound, "titles.copy_not_found", "Copy not found", "No copy was found with identifier 17.");
    }

    [Fact]
    public async Task Rule_055_1_withdraws_a_copy_answers_204_and_both_route_values_reach_koha()
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Post, "/api/v1/titles/42/copies/17/withdrawn");

        await AssertNoContentAsync(response);
        Assert.Equal(["readCopyStatus 42 17", "setCopyWithdrawn 42 17 withdrawn"], host.Edit.Calls);
    }

    [Fact]
    public async Task Rule_055_2_puts_a_copy_on_loan_back_answers_204_and_both_route_values_reach_koha()
    {
        var host = new Gateways();
        host.Edit.CopyStatus = ["checked_out", "withdrawn"];
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Delete, "/api/v1/titles/42/copies/17/withdrawn");

        await AssertNoContentAsync(response);
        Assert.Equal(["readCopyStatus 42 17", "setCopyWithdrawn 42 17 back"], host.Edit.Calls);
    }

    [Theory]
    [InlineData("checked_out", "titles.copy_on_loan", "Copy on loan", "This copy is on loan. Check it in first.")]
    [InlineData("on_hold", "titles.copy_set_aside", "Copy reserved", "This copy is reserved for a patron. Withdraw it after the reservation is collected or cancelled.")]
    public async Task Rule_055_1_a_copy_on_loan_or_reserved_answers_409_with_its_text_and_nothing_is_written(
        string status,
        string code,
        string title,
        string detail)
    {
        var host = new Gateways();
        host.Edit.CopyStatus = [status];
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, HttpMethod.Post, "/api/v1/titles/42/copies/17/withdrawn");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.Conflict, code, title, detail);
        Assert.Equal(["readCopyStatus 42 17"], host.Edit.Calls);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("DELETE")]
    public async Task Rule_055_3_a_copy_that_the_title_does_not_have_answers_404_with_its_number(string method)
    {
        var host = new Gateways();
        host.Edit.CopyStatus = null;
        await using var factory = HostWith(host);

        using var response = await SendAsync(factory, new HttpMethod(method), "/api/v1/titles/42/copies/17/withdrawn");

        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.NotFound, "titles.copy_not_found", "Copy not found", "No copy was found with identifier 17.");
    }

    public static TheoryData<string, string, string> InvalidNumbers => new()
    {
        { "PUT", "/api/v1/titles/042", "titles.invalid_identifier" },
        { "DELETE", "/api/v1/titles/0", "titles.invalid_identifier" },
        { "PUT", "/api/v1/titles/x/copies/17", "titles.invalid_identifier" },
        { "DELETE", "/api/v1/titles/42/copies/2147483648", "titles.invalid_copy_identifier" },
        { "PUT", "/api/v1/titles/42/copies/017", "titles.invalid_copy_identifier" },
        { "POST", "/api/v1/titles/x/copies/17/lost", "titles.invalid_identifier" },
        { "DELETE", "/api/v1/titles/42/copies/0/lost", "titles.invalid_copy_identifier" },
        { "DELETE", "/api/v1/titles/x/copies/17/damaged", "titles.invalid_identifier" },
        { "DELETE", "/api/v1/titles/42/copies/017/damaged", "titles.invalid_copy_identifier" },
        { "POST", "/api/v1/titles/x/copies/17/withdrawn", "titles.invalid_identifier" },
        { "DELETE", "/api/v1/titles/42/copies/0/withdrawn", "titles.invalid_copy_identifier" },
    };

    [Theory]
    [MemberData(nameof(InvalidNumbers))]
    public async Task Rule_1_an_invalid_number_answers_400_without_calling_koha(string method, string path, string code)
    {
        var host = new Gateways();
        await using var factory = HostWith(host);

        var body = method != "PUT" ? null
            : path.Contains("/copies/", StringComparison.Ordinal) ? """{"barcode":"B1"}""" : """{"title":"T"}""";
        using var response = await SendAsync(factory, new HttpMethod(method), path, body);

        var title = code == "titles.invalid_identifier" ? "Invalid title identifier" : "Invalid copy identifier";
        var detail = code == "titles.invalid_identifier"
            ? "The title identifier must be a valid positive identifier."
            : "The copy identifier must be a valid positive identifier.";
        await ProblemAssert.HasShapeAsync(response, HttpStatusCode.BadRequest, code, title, detail);
        Assert.Empty(host.Calls);
    }

    [Fact]
    public async Task Refuses_every_route_without_staff_sign_in_without_calling_koha()
    {
        var host = new Gateways();
        await using var factory = HostWith(host);
        var client = factory.CreateClient();
        var cancellation = TestContext.Current.CancellationToken;

        using var updated = await client.PutAsync("/api/v1/titles/42", Json(Title), cancellation);
        using var deleted = await client.DeleteAsync("/api/v1/titles/42", cancellation);
        using var copy = await client.PutAsync("/api/v1/titles/42/copies/17", Json("""{"barcode":"B1"}"""), cancellation);
        using var deletedCopy = await client.DeleteAsync("/api/v1/titles/42/copies/17", cancellation);
        using var lost = await client.PostAsync("/api/v1/titles/42/copies/17/lost", null, cancellation);
        using var found = await client.DeleteAsync("/api/v1/titles/42/copies/17/lost", cancellation);
        using var repaired = await client.DeleteAsync("/api/v1/titles/42/copies/17/damaged", cancellation);
        using var withdrawn = await client.PostAsync("/api/v1/titles/42/copies/17/withdrawn", null, cancellation);
        using var putBack = await client.DeleteAsync("/api/v1/titles/42/copies/17/withdrawn", cancellation);

        Assert.All([updated, deleted, copy, deletedCopy, lost, found, repaired, withdrawn, putBack], response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
        Assert.Empty(host.Calls);
    }

    private static ApiTestHostFactory HostWith(Gateways host) =>
        new(services =>
        {
            services.RemoveAll<IListMaterialTypesGateway>();
            services.RemoveAll<IUpdateTitleGateway>();
            services.RemoveAll<IDeleteTitleGateway>();
            services.RemoveAll<IUpdateCopyGateway>();
            services.RemoveAll<IDeleteCopyGateway>();
            services.RemoveAll<IGetItemGateway>();
            services.RemoveAll<ICopyStatusGateway>();
            services.RemoveAll<ICopyDamagedGateway>();
            services.RemoveAll<IImageStorageGateway<TitleId>>();
            services.RemoveAll<IReadCatalogueEntriesGateway>();
            services.AddSingleton<IListMaterialTypesGateway>(host.Lists);
            services.AddSingleton<IUpdateTitleGateway>(host.Edit);
            services.AddSingleton<IDeleteTitleGateway>(host.Edit);
            services.AddSingleton<IUpdateCopyGateway>(host.Edit);
            services.AddSingleton<IDeleteCopyGateway>(host.Edit);
            services.AddSingleton<IGetItemGateway>(host.Edit);
            services.AddSingleton<ICopyStatusGateway>(host.Edit);
            services.AddSingleton<ICopyDamagedGateway>(host.Edit);
            services.AddSingleton<IImageStorageGateway<TitleId>>(host.Covers);
            services.AddSingleton<IReadCatalogueEntriesGateway>(host.Lists);
        });

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");

    private static async Task<HttpResponseMessage> SendAsync(ApiTestHostFactory factory, HttpMethod method, string path, string? body = null)
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : Json(body) };
        return await factory.CreateStaffClient().SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task AssertNoContentAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>The gateways of one test: Koha's two lists, the edit gateways, and the cover storage.</summary>
    private sealed class Gateways
    {
        public FakeTitleGateways Lists { get; } = new();

        public FakeTitleEditGateways Edit { get; } = new();

        public FakeImageStorageGateway<TitleId> Covers { get; } = new();

        /// <summary>Every call to Koha or the storage.</summary>
        public IReadOnlyList<string> Calls => [.. Lists.Calls, .. Edit.Calls, .. Covers.Calls];
    }
}
