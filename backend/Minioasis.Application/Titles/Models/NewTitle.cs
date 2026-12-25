using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Requests;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The fields of a title to add, after every rule of brief 013, rules 2 to 5, brief 032, rules 1 to 3 and 7, brief 048,
/// rule 1, and brief 050, rule 2, that needs no call to the library system has passed. Whether the material type exists,
/// and whether the publisher, the series, and the tags are entries of their lists, is checked afterwards, against the
/// library system (brief 032, part 3).
/// </summary>
public sealed class NewTitle
{
    /// <summary>The most languages that a title may have (brief 032, rule 2).</summary>
    public const int MaximumLanguages = 10;

    /// <summary>The most tags that a title may have (brief 032, rule 3).</summary>
    public const int MaximumTags = 20;

    private const int MaximumTextLength = 255;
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
    /// The ISBN without spaces and hyphens, with an upper-case X, or null when the book has none (brief 032, rule 1). For
    /// an edit it may instead be the value held now, only trimmed (brief 014, rule 2).
    /// </summary>
    public string? Isbn
    {
        get; private init;
    }

    /// <summary>
    /// The ISSN in its stored form, such as <c>0376-4583</c>, or null when the title has none (brief 048, rule 1). For an
    /// edit it may instead be the value held now, only trimmed (brief 014, rule 2).
    /// </summary>
    public string? Issn
    {
        get; private init;
    }

    public string? ClassMark
    {
        get; private init;
    }

    /// <summary>The author, or null when the title has none (brief 032, rule 7).</summary>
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
    /// The trimmed language codes, 1 to 10, each once, in the order chosen (brief 032, rule 2): codes of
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
    /// Checks that <c>noIsbn</c> and <c>noAuthor</c> are given, then the fields in the order of the contract's
    /// <c>NewTitle</c>, and stops at the first that is not valid. Every text is trimmed first (rule 2).
    /// </summary>
    public static bool TryCreate(
        AddTitleRequest request,
        [NotNullWhen(true)] out NewTitle? title,
        [NotNullWhen(false)] out ApplicationErrorDefinition? error) =>
        TryCreate(request, current: null, out title, out error);

    /// <summary>
    /// Checks the body as <see cref="TryCreate(AddTitleRequest, out NewTitle?, out ApplicationErrorDefinition?)"/>
    /// does, and also accepts four values that <paramref name="current"/>, the fields that the record holds now, has in
    /// the same place: a binding that is not in the list, an ISBN or an ISSN that is not valid (brief 014, rule 2), and a
    /// language that is not one of the three (brief 050, rule 2). A held value is trimmed before the comparison, so that
    /// a value from the data migration with outer white space can be saved; the trimmed value is written, and an ISBN or
    /// an ISSN is not changed in another way. The binding is the last field checked.
    /// </summary>
    public static bool TryCreate(
        AddTitleRequest request,
        StoredTitle? current,
        [NotNullWhen(true)] out NewTitle? title,
        [NotNullWhen(false)] out ApplicationErrorDefinition? error)
    {
        title = null;
        if (request.NoIsbn is not { } noIsbn || request.NoAuthor is not { } noAuthor)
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

            if (!IsbnFormat.TryValid(typedIsbn, out isbn))
            {
                if (!TextFields.IsHeld(typedIsbn, current?.Isbn))
                {
                    error = TitleErrorDefinitions.InvalidIsbn;
                    return false;
                }

                isbn = typedIsbn;
            }
        }

        // Brief 048, rule 1: the ISSN is optional and does not depend on noIsbn.
        string? issn = null;
        if (TextFields.Optional(request.Issn) is { } typedIssn && !IssnFormat.TryValid(typedIssn, out issn))
        {
            if (!TextFields.IsHeld(typedIssn, current?.Issn))
            {
                error = TitleErrorDefinitions.InvalidIssn;
                return false;
            }

            issn = typedIssn;
        }

        var classMark = TextFields.Optional(request.ClassMark);
        if (classMark is not null && !IsClassMark(classMark))
        {
            error = TitleErrorDefinitions.InvalidClassMark;
            return false;
        }

        string? author = null;
        if (!noAuthor)
        {
            if (!TryOptionalText(request.Author, out author))
            {
                error = TitleErrorDefinitions.InvalidAuthor;
                return false;
            }

            if (author is null)
            {
                error = TitleErrorDefinitions.AuthorRequired;
                return false;
            }
        }

        var publisherId = TextFields.Optional(request.PublisherId);
        var seriesId = TextFields.Optional(request.SeriesId);
        if (!TryOptionalText(request.Subject, out var subject))
        {
            error = TitleErrorDefinitions.InvalidSubject;
            return false;
        }

        if (!TryDistinct(request.LanguageIds, MaximumLanguages, out var languageIds)
            || languageIds.Count == 0
            || languageIds.Any(languageId =>
                !TitleLanguage.IsKnown(languageId)
                && !(current?.LanguageIds.Any(held => TextFields.IsHeld(languageId, held)) ?? false)))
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
            && !TextFields.IsHeld(binding, current?.Binding))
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
