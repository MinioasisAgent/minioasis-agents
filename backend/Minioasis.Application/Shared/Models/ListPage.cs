using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Minioasis.Application.Shared.Models;

/// <summary>
/// One page of a list that the library system reads a page at a time: the page number, counted from 1, and the page
/// size, from 1 to <see cref="MaximumSize"/> (brief 016, part 3, rule 2; EX-014).
/// </summary>
public sealed record ListPage
{
    /// <summary>The largest page size.</summary>
    public const int MaximumSize = 100;

    private ListPage(int number, int size)
    {
        Number = number;
        Size = size;
    }

    public int Number
    {
        get;
    }

    public int Size
    {
        get;
    }

    /// <summary>Accepts a page number of at least 1 and a page size from 1 to <see cref="MaximumSize"/>.</summary>
    public static bool TryCreate(int number, int size, [NotNullWhen(true)] out ListPage? page)
    {
        page = number >= 1 && size is >= 1 and <= MaximumSize ? new ListPage(number, size) : null;
        return page is not null;
    }

    /// <summary>
    /// Accepts the page number and the page size as the text of a query parameter: ASCII digits only, whose value fits
    /// in a 32-bit signed integer, then as <see cref="TryCreate(int, int, out ListPage?)"/>. A missing value, white
    /// space, a sign, a decimal point, or any other character is refused.
    /// </summary>
    public static bool TryParse(string? number, string? size, [NotNullWhen(true)] out ListPage? page)
    {
        page = null;
        return WholeNumber(number) is { } pageNumber
            && WholeNumber(size) is { } pageSize
            && TryCreate(pageNumber, pageSize, out page);
    }

    private static int? WholeNumber(string? text) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;
}
