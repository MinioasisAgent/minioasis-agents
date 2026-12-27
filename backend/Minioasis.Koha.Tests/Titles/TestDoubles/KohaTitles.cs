using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Minioasis.Koha.Tests.Titles.TestDoubles;

/// <summary>
/// Titles and copies for the tests, and Koha's answers about them, shaped as the test Koha (26.11) sends them.
/// </summary>
internal static class KohaTitles
{
    /// <summary>
    /// The record of a title with every field of rule 7, as the test Koha returned it to <c>getBiblio</c> with
    /// <c>Accept: application/marc-in-json</c> on 2026-12-09, Koha's own fields 005 and 999 included.
    /// </summary>
    public const string CompleteRecord = """
        {"fields":[{"005":"20261209161721.0"},{"020":{"subfields":[{"a":"9789570812345"},{"q":"paperback"}],"ind1":" ","ind2":" "}},{"041":{"ind1":" ","ind2":" ","subfields":[{"a":"chi"}]}},{"084":{"subfields":[{"a":"851.486"},{"2":"ncsclt"}],"ind1":" ","ind2":" "}},{"100":{"ind2":" ","ind1":"1","subfields":[{"a":"羅智成"}]}},{"245":{"subfields":[{"a":"光之書"}],"ind2":"0","ind1":"1"}},{"264":{"subfields":[{"b":"聯經"}],"ind2":"1","ind1":" "}},{"653":{"subfields":[{"a":"現代詩"}],"ind2":" ","ind1":" "}},{"942":{"ind2":" ","ind1":" ","subfields":[{"c":"BK"}]}},{"999":{"subfields":[{"c":"42"},{"d":"42"}],"ind2":" ","ind1":" "}}],"leader":"00301nam a22001457a 4500"}
        """;

    /// <summary>A checked title. Without an author it is marked as having none, and its language is Chinese unless given.</summary>
    public static NewTitle Title(
        string title = "光之書",
        string materialTypeId = "BK",
        string? isbn = null,
        string? issn = null,
        string? classMark = null,
        string? author = null,
        string? publisherId = null,
        string? seriesId = null,
        string? subject = null,
        string[]? languageIds = null,
        string[]? tagIds = null,
        string? binding = null)
    {
        var request = new AddTitleRequest
        {
            Title = title,
            MaterialTypeId = materialTypeId,
            Isbn = Field(isbn),
            NoIsbn = isbn is null,
            Issn = Field(issn),
            ClassMark = Field(classMark),
            NoAuthor = author is null,
            Author = Field(author),
            PublisherId = Field(publisherId),
            SeriesId = Field(seriesId),
            Subject = Field(subject),
            LanguageIds = languageIds ?? ["chi"],
            TagIds = tagIds is null ? null : tagIds,
            Binding = Field(binding),
        };
        return NewTitle.TryCreate(request, out var created, out var error)
            ? created
            : throw new ArgumentException($"The test title is not valid: {error.Code}.");
    }

    public static NewCopy Copy(string barcode, string? shelfMark = null, string? sourceId = null, decimal? price = null) =>
        NewCopy.TryCreate(
            new AddCopyRequest("1")
            {
                Barcode = barcode,
                ShelfMark = Field(shelfMark),
                SourceId = Field(sourceId),
                Price = price is { } value ? value : null,
            },
            out var copy,
            out var error)
            ? copy
            : throw new ArgumentException($"The test copy is not valid: {error.Code}.");

    public static TitleId Id(int value) =>
        TitleId.TryCreate(value, out var titleId) ? titleId : throw new ArgumentOutOfRangeException(nameof(value));

    public static ItemId CopyId(int value) =>
        ItemId.TryCreate(value, out var copyId) ? copyId : throw new ArgumentOutOfRangeException(nameof(value));

    /// <summary>An answer with the media type of MARC-in-JSON, as Koha sends <c>getBiblio</c>.</summary>
    public static HttpResponseMessage Marc(string json)
    {
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes(json));
        content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/marc-in-json");
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    }

    /// <summary>A record whose <c>fields</c> are <paramref name="fields"/>, a JSON array.</summary>
    public static HttpResponseMessage Record(string fields) =>
        Marc($$"""{"leader":"00301nam a22001457a 4500","fields":{{fields}}}""");

    /// <summary>
    /// The record as JSON, as the test Koha returned it to <c>getBiblio</c> with <c>Accept: application/json</c> on
    /// 2026-12-12, shortened. <paramref name="timestamp"/> and <paramref name="creationDate"/> are the JSON values of
    /// <c>timestamp</c> and <c>creation_date</c>.
    /// </summary>
    public static HttpResponseMessage BiblioJson(
        string timestamp = "\"2026-12-11T10:59:04+08:00\"",
        string creationDate = "\"2026-12-11\"") =>
        KohaResponses.Json(
            HttpStatusCode.OK,
            $$"""{"author":"羅智成","biblio_id":42,"creation_date":{{creationDate}},"item_type":"BK","timestamp":{{timestamp}},"title":"光之書"}""");

    /// <summary>
    /// An item as <c>getBiblioItems</c> returns it with <c>x-koha-embed: _status,checkout</c>, shortened.
    /// <paramref name="status"/>, <paramref name="checkouts"/>, <paramref name="lastCheckout"/>, <paramref name="price"/>,
    /// <paramref name="checkout"/>, <paramref name="acquisitionDate"/>, and <paramref name="timestamp"/> are the JSON
    /// values of <c>_status</c>, <c>checkouts_count</c>, <c>last_checkout_date</c>, <c>replacement_price</c>,
    /// <c>checkout</c>, <c>acquisition_date</c>, and <c>timestamp</c>; <paramref name="damaged"/> is the JSON value of
    /// <c>damaged_status</c>.
    /// </summary>
    public static string CopyJson(
        int itemId,
        string? barcode = null,
        string? callNumber = null,
        string? source = null,
        string status = """["available"]""",
        string checkouts = "null",
        string lastCheckout = "null",
        string price = "null",
        string checkout = "null",
        string acquisitionDate = "\"2026-11-23\"",
        string timestamp = "\"2026-11-23T08:00:00+08:00\"",
        string damaged = "0") =>
        $$"""
        {"item_id":{{itemId}},"biblio_id":42,"external_id":{{JsonText(barcode)}},"callnumber":{{JsonText(callNumber)}},"acquisition_source":{{JsonText(source)}},"_status":{{status}},"checkouts_count":{{checkouts}},"last_checkout_date":{{lastCheckout}},"replacement_price":{{price}},"checkout":{{checkout}},"damaged_status":{{damaged}},"home_library_id":"TEST","acquisition_date":{{acquisitionDate}},"timestamp":{{timestamp}}}
        """;

    /// <summary>
    /// A checkout as <c>getBiblioItems</c> embeds it with <c>x-koha-embed: checkout</c> (test Koha, 26.11, 2026-12-13),
    /// shortened.
    /// </summary>
    /// <summary>
    /// Koha's embedded checkout of an item. <paramref name="patron"/> is the JSON of the checkout's embedded
    /// <c>patron</c>, or <c>null</c> to leave the property out.
    /// </summary>
    public static string CheckoutJson(int patronId, string dueDate, string? patron = null) =>
        $$"""
        {"checkout_date":"2026-12-13T20:25:10+08:00","checkout_id":1,"due_date":{{JsonText(dueDate)}},"item_id":3,"library_id":"TEST","patron_id":{{patronId}},"renewals_count":0{{(patron is null ? "" : $",\"patron\":{patron}")}}}
        """;

    public static HttpResponseMessage Items(params string[] items) =>
        KohaResponses.Json(HttpStatusCode.OK, $"[{string.Join(',', items)}]");

    public static HttpResponseMessage BiblioNotFound() =>
        KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Bibliographic record not found","error_code":"not_found"}""");

    private static string JsonText(string? text) => text is null ? "null" : JsonSerializer.Serialize(text);

    private static string? Field(string? text) => text is null ? null : text;
}
