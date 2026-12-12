using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Net.Http.Headers;
using System.Text;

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

    public static NewTitle Title(
        string title = "光之書",
        string materialTypeId = "BK",
        string? isbn = null,
        string? classMark = null,
        string? author = null,
        string? publisher = null,
        string? subject = null,
        string? languageId = null,
        string? binding = null)
    {
        var request = new AddTitleRequest
        {
            Title = SubmittedField.Of(title),
            MaterialTypeId = SubmittedField.Of(materialTypeId),
            Isbn = Field(isbn),
            ClassMark = Field(classMark),
            Author = Field(author),
            Publisher = Field(publisher),
            Subject = Field(subject),
            LanguageId = Field(languageId),
            Binding = Field(binding),
        };
        return NewTitle.TryCreate(request, out var created, out var error)
            ? created
            : throw new ArgumentException($"The test title is not valid: {error.Code}.");
    }

    public static NewCopy Copy(string barcode, string? shelfMark = null, string? source = null) =>
        NewCopy.TryCreate(
            new AddCopyRequest("1") { Barcode = SubmittedField.Of(barcode), ShelfMark = Field(shelfMark), Source = Field(source) },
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

    public static HttpResponseMessage Items(params string[] items) =>
        KohaResponses.Json(HttpStatusCode.OK, $"[{string.Join(',', items)}]");

    public static HttpResponseMessage BiblioNotFound() =>
        KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Bibliographic record not found","error_code":"not_found"}""");

    private static SubmittedField Field(string? text) => text is null ? SubmittedField.Absent : SubmittedField.Of(text);
}
