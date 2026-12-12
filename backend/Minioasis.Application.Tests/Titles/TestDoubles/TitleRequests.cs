using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Titles.Requests;

namespace Minioasis.Application.Tests.Titles.TestDoubles;

/// <summary>
/// Requests of the title capability for the tests.
/// </summary>
internal static class TitleRequests
{
    /// <summary>A title with only the two required fields, which passes every rule.</summary>
    public static AddTitleRequest Minimal => new()
    {
        Title = SubmittedField.Of("光之書"),
        MaterialTypeId = SubmittedField.Of("BK"),
    };

    /// <summary>A title with every field, which passes every rule.</summary>
    public static AddTitleRequest Complete => new()
    {
        Title = SubmittedField.Of("光之書"),
        MaterialTypeId = SubmittedField.Of("BK"),
        Isbn = SubmittedField.Of("978-957-08-1234-5"),
        ClassMark = SubmittedField.Of("851.486"),
        Author = SubmittedField.Of("羅智成"),
        Publisher = SubmittedField.Of("聯經"),
        Subject = SubmittedField.Of("現代詩"),
        LanguageId = SubmittedField.Of("chi"),
        Binding = SubmittedField.Of("paperback"),
    };

    public static AddCopyRequest Copy(string? id, string? barcode, string? shelfMark = null, string? source = null) =>
        new(id)
        {
            Barcode = barcode is null ? SubmittedField.Absent : SubmittedField.Of(barcode),
            ShelfMark = shelfMark is null ? SubmittedField.Absent : SubmittedField.Of(shelfMark),
            Source = source is null ? SubmittedField.Absent : SubmittedField.Of(source),
        };
}
