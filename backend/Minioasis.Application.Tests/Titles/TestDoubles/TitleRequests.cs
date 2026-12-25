using Minioasis.Application.Titles.Requests;

namespace Minioasis.Application.Tests.Titles.TestDoubles;

/// <summary>
/// Requests of the title capability for the tests.
/// </summary>
internal static class TitleRequests
{
    /// <summary>A title with only the required fields, without an ISBN and an author, which passes every rule.</summary>
    public static AddTitleRequest Minimal => new()
    {
        Title = "光之書",
        MaterialTypeId = "BK",
        NoIsbn = true,
        NoAuthor = true,
        LanguageIds = ["chi"],
    };

    /// <summary>A title with every field, which passes every rule.</summary>
    public static AddTitleRequest Complete => new()
    {
        Title = "光之書",
        MaterialTypeId = "BK",
        Isbn = "978-957-08-1234-3",
        NoIsbn = false,
        Issn = "0376 4583",
        ClassMark = "851.486",
        NoAuthor = false,
        Author = "羅智成",
        PublisherId = "6",
        SeriesId = "31",
        Subject = "現代詩",
        LanguageIds = ["chi", "eng"],
        TagIds = ["41", "40"],
        Binding = "paperback",
    };

    public static AddCopyRequest Copy(string? id, string? barcode, string? shelfMark = null, string? sourceId = null) =>
        new(id)
        {
            Barcode = barcode is null ? null : barcode,
            ShelfMark = shelfMark is null ? null : shelfMark,
            SourceId = sourceId is null ? null : sourceId,
        };
}
