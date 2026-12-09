using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Requests;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The fields of a copy to add, after every rule of brief 013, rule 6, has passed.
/// </summary>
public sealed class NewCopy
{
    private const int MaximumBarcodeLength = 32;
    private const int MaximumShelfMarkLength = 255;

    private NewCopy(string barcode, string? shelfMark)
    {
        Barcode = barcode;
        ShelfMark = shelfMark;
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
    /// Checks the body, then the fields in the order of the contract's <c>NewCopy</c>, and stops at the first that is
    /// not valid. The title's number is not checked here.
    /// </summary>
    public static bool TryCreate(
        AddCopyRequest request,
        [NotNullWhen(true)] out NewCopy? copy,
        [NotNullWhen(false)] out ApplicationErrorDefinition? error)
    {
        ArgumentNullException.ThrowIfNull(request);
        copy = null;

        if (request.IsMalformed || request.Barcode.IsWrongType || request.ShelfMark.IsWrongType)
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
        copy = new NewCopy(barcode, shelfMark);
        return true;
    }
}
