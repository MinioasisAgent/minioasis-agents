using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Requests;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The fields of a copy to add or to save, after every rule of brief 013, rule 6, has passed. Whether the source is in
/// the source list is checked afterwards, against the library system (brief 026, rule 5).
/// </summary>
public sealed class NewCopy
{
    private const int MaximumBarcodeLength = 32;
    private const int MaximumShelfMarkLength = 255;

    private NewCopy(string barcode, string? shelfMark, string? source)
    {
        Barcode = barcode;
        ShelfMark = shelfMark;
        Source = source;
    }

    /// <summary>The trimmed barcode, in the letter case that the client sent.</summary>
    public string Barcode
    {
        get;
    }

    public string? ShelfMark
    {
        get;
    }

    /// <summary>
    /// The trimmed source, or null for none (brief 026, rule 5). After the use case's check, it is spelled as the
    /// library system holds it.
    /// </summary>
    public string? Source
    {
        get;
    }

    /// <summary>
    /// Checks the body, then the fields in the order of the contract's <c>NewCopy</c>, and stops at the first that is
    /// not valid. The title's number is not checked here. A source that is missing, null, or empty after trimming is
    /// none, as for a shelf mark (brief 026, rule 5).
    /// </summary>
    public static bool TryCreate(
        AddCopyRequest request,
        [NotNullWhen(true)] out NewCopy? copy,
        [NotNullWhen(false)] out ApplicationErrorDefinition? error)
    {
        ArgumentNullException.ThrowIfNull(request);
        copy = null;

        if (request.IsMalformed || request.Barcode.IsWrongType || request.ShelfMark.IsWrongType || request.Source.IsWrongType)
        {
            error = TitleErrorDefinitions.InvalidRequest;
            return false;
        }

        if (!TextFields.TryRequired(request.Barcode, MaximumBarcodeLength, out var barcode))
        {
            error = TitleErrorDefinitions.InvalidBarcode;
            return false;
        }

        var shelfMark = TextFields.Optional(request.ShelfMark);
        if (shelfMark?.Length > MaximumShelfMarkLength)
        {
            error = TitleErrorDefinitions.InvalidShelfMark;
            return false;
        }

        error = null;
        copy = new NewCopy(barcode, shelfMark, TextFields.Optional(request.Source));
        return true;
    }

    /// <summary>The same copy with <paramref name="source"/>, which the use case has checked (brief 026, rule 5).</summary>
    public NewCopy WithSource(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new NewCopy(Barcode, ShelfMark, source);
    }
}
