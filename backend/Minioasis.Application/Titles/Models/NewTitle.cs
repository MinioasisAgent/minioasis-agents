using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Requests;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The fields of a title to add, after every rule of brief 013, rules 2 to 5, brief 032, rules 1 to 3, brief 048, rule 1,
/// and brief 050, rule 2, that needs no call to the library system has passed. Whether the material type exists, and
/// whether the publisher, the series, and the tags are entries of their lists, is checked afterwards, against the
/// library system (brief 032, part 3).
/// </summary>
public sealed class NewTitle
{
    /// <summary>The most languages that a title may have (brief 032, rule 2).</summary>
    public const int MaximumLanguages = 10;

    /// <summary>The most tags that a title may have (brief 032, rule 3).</summary>
    public const int MaximumTags = 20;

    private const int MaximumTextLength = 255;
    private const int ShortIsbnPrefixLength = 9;
    private const int LongIsbnLength = 13;
    private const int ClassMarkDigits = 3;
    private const int MaximumClassMarkDecimals = 8;

    /// <summary>The four bindings that a title may have (brief 013, rule 5), written as the library system stores them.</summary>
    private static readonly string[] Bindings = ["paperback", "hardcover", "thread-bound", "spiral"];

    private NewTitle()
    {
    }

    public string Title { get; private init; } = string.Empty;

    public string MaterialTypeId { get; private init; } = string.Empty;

    /// <summary>
    /// The ISBN without spaces and hyphens, with an upper-case X, or null when the book has none (brief 032, rule 1).
    /// </summary>
    public string? Isbn
    {
        get; private init;
    }

    /// <summary>The ISSN in its stored form, such as <c>0376-4583</c>, or null when the title has none (brief 048, rule 1).</summary>
    public string? Issn
    {
        get; private init;
    }

    public string? ClassMark
    {
        get; private init;
    }

    public string? Author
    {
        get; private init;
    }

    /// <summary>The trimmed value for <c>264 $b</c>: the number of a publisher, or for an edit the value held now.</summary>
    public string? PublisherId
    {
        get; private init;
    }

    /// <summary>The trimmed value for <c>490 $a</c>: the number of a series, or for an edit the value held now.</summary>
    public string? SeriesId
    {
        get; private init;
    }

    public string? Subject
    {
        get; private init;
    }

    /// <summary>
    /// The trimmed language codes, 0 to 10, each once, in the order chosen (brief 032, rule 2): codes of
    /// <see cref="TitleLanguage.All"/>, or for an edit codes held now (brief 050, rule 2).
    /// </summary>
    public IReadOnlyList<string> LanguageIds { get; private init; } = [];

    /// <summary>
    /// The trimmed values for the <c>690 $a</c> fields, 0 to 20, each once, in the order chosen: the numbers of tags, or
    /// for an edit values held now (brief 032, rule 3).
    /// </summary>
    public IReadOnlyList<string> TagIds { get; private init; } = [];

    public string? Binding
    {
        get; private init;
    }

    /// <summary>
    /// Checks that <c>noIsbn</c> is given, then the fields in the order of the contract's <c>NewTitle</c>, and stops at
    /// the first that is not valid. Every text is trimmed first (rule 2).
    /// </summary>
    public static bool TryCreate(
        AddTitleRequest request,
        [NotNullWhen(true)] out NewTitle? title,
        [NotNullWhen(false)] out ApplicationErrorDefinition? error) =>
        TryCreate(request, keptBinding: null, keptLanguageIds: [], out title, out error);

    /// <summary>
    /// Checks the body as <see cref="TryCreate(AddTitleRequest, out NewTitle?, out ApplicationErrorDefinition?)"/>
    /// does, and also accepts <paramref name="keptBinding"/>, the binding that the record holds now, when it is not in
    /// the list (brief 014, rule 2), and each of <paramref name="keptLanguageIds"/>, the language codes that the record
    /// holds now, when it is not one of the three languages (brief 050, rule 2). A kept value is trimmed before the
    /// comparison, so that a value from the data migration with outer white space can be saved; the trimmed value is
    /// written. The binding is the last field checked.
    /// </summary>
    public static bool TryCreate(
        AddTitleRequest request,
        string? keptBinding,
        IReadOnlyList<string> keptLanguageIds,
        [NotNullWhen(true)] out NewTitle? title,
        [NotNullWhen(false)] out ApplicationErrorDefinition? error)
    {
        title = null;
        if (request.NoIsbn is not { } noIsbn)
        {
            error = RequestErrorDefinitions.InvalidRequest;
            return false;
        }

        if (!TextFields.TryRequired(request.Title, MaximumTextLength, out var titleText))
        {
            error = TitleErrorDefinitions.InvalidTitle;
            return false;
        }

        if (TextFields.Optional(request.MaterialTypeId) is not { } materialTypeId)
        {
            error = TitleErrorDefinitions.InvalidMaterialType;
            return false;
        }

        string? isbn = null;
        if (!noIsbn)
        {
            if (TextFields.Optional(request.Isbn) is not { } typedIsbn)
            {
                error = TitleErrorDefinitions.IsbnRequired;
                return false;
            }

            if (!TryIsbn(typedIsbn, out isbn))
            {
                error = TitleErrorDefinitions.InvalidIsbn;
                return false;
            }
        }

        // Brief 048, rule 1: the ISSN is optional and does not depend on noIsbn.
        string? issn = null;
        if (TextFields.Optional(request.Issn) is { } typedIssn && !IssnFormat.TryStoredForm(typedIssn, out issn))
        {
            error = TitleErrorDefinitions.InvalidIssn;
            return false;
        }

        var classMark = TextFields.Optional(request.ClassMark);
        if (classMark is not null && !IsClassMark(classMark))
        {
            error = TitleErrorDefinitions.InvalidClassMark;
            return false;
        }

        if (!TryOptionalText(request.Author, out var author))
        {
            error = TitleErrorDefinitions.InvalidAuthor;
            return false;
        }

        var publisherId = TextFields.Optional(request.PublisherId);
        var seriesId = TextFields.Optional(request.SeriesId);
        if (!TryOptionalText(request.Subject, out var subject))
        {
            error = TitleErrorDefinitions.InvalidSubject;
            return false;
        }

        if (!TryDistinct(request.LanguageIds, MaximumLanguages, out var languageIds)
            || languageIds.Any(languageId =>
                !TitleLanguage.IsKnown(languageId)
                && !keptLanguageIds.Any(held => string.Equals(languageId, held.Trim(), StringComparison.Ordinal))))
        {
            error = TitleErrorDefinitions.InvalidLanguage;
            return false;
        }

        if (!TryDistinct(request.TagIds, MaximumTags, out var tagIds))
        {
            error = TitleErrorDefinitions.InvalidTag;
            return false;
        }

        var binding = TextFields.Optional(request.Binding);
        if (binding is not null
            && !Bindings.Contains(binding, StringComparer.Ordinal)
            && !string.Equals(binding, keptBinding?.Trim(), StringComparison.Ordinal))
        {
            error = TitleErrorDefinitions.InvalidBinding;
            return false;
        }

        title = new NewTitle
        {
            Title = titleText,
            MaterialTypeId = materialTypeId,
            Isbn = isbn,
            Issn = issn,
            ClassMark = classMark,
            Author = author,
            PublisherId = publisherId,
            SeriesId = seriesId,
            Subject = subject,
            LanguageIds = languageIds,
            TagIds = tagIds,
            Binding = binding,
        };
        error = null;
        return true;
    }

    /// <summary>
    /// The trimmed texts of a list that is absent (none) or holds at most <paramref name="maximum"/> texts, none of
    /// them empty after trimming and none twice, compared exactly (brief 032, rules 2 and 3).
    /// </summary>
    private static bool TryDistinct(IReadOnlyList<string?>? texts, int maximum, out IReadOnlyList<string> values)
    {
        values = [];
        if (texts is null)
        {
            return true;
        }

        string?[] trimmed = [.. texts.Select(text => text?.Trim())];
        if (trimmed.Length > maximum
            || trimmed.Any(string.IsNullOrEmpty)
            || trimmed.Distinct(StringComparer.Ordinal).Count() != trimmed.Length)
        {
            return false;
        }

        values = [.. trimmed.OfType<string>()];
        return true;
    }

    private static bool TryOptionalText(string? text, out string? value)
    {
        value = TextFields.Optional(text);
        return value is null || value.Length <= MaximumTextLength;
    }

    /// <summary>
    /// Once every space and hyphen is removed, 13 ASCII digits, or 9 ASCII digits followed by an ASCII digit or X. A
    /// lower-case x becomes X. The check digit is not tested (brief 013, rule 3).
    /// </summary>
    private static bool TryIsbn(string trimmed, [NotNullWhen(true)] out string? value)
    {
        var compact = string.Concat(trimmed.Where(character => character is not (' ' or '-')));
        if (compact.Length == ShortIsbnPrefixLength + 1 && compact[^1] == 'x')
        {
            compact = compact[..^1] + "X";
        }

        var valid = compact.Length == LongIsbnLength
            ? compact.All(char.IsAsciiDigit)
            : compact.Length == ShortIsbnPrefixLength + 1
                && compact[..ShortIsbnPrefixLength].All(char.IsAsciiDigit)
                && (char.IsAsciiDigit(compact[^1]) || compact[^1] == 'X');
        value = valid ? compact : null;
        return valid;
    }

    /// <summary>
    /// Three ASCII digits, optionally followed by a point and 1 to 8 ASCII digits, as in the New Classification Scheme
    /// for Chinese Libraries (rule 4). Whether the class exists is not checked.
    /// </summary>
    private static bool IsClassMark(string text)
    {
        if (text.Length < ClassMarkDigits || !text[..ClassMarkDigits].All(char.IsAsciiDigit))
        {
            return false;
        }

        if (text.Length == ClassMarkDigits)
        {
            return true;
        }

        var decimals = text[(ClassMarkDigits + 1)..];
        return text[ClassMarkDigits] == '.'
            && decimals.Length is >= 1 and <= MaximumClassMarkDecimals
            && decimals.All(char.IsAsciiDigit);
    }
}
