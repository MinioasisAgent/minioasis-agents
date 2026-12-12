using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Requests;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The fields of a title to add, after every rule of brief 013, rules 2 to 5, that needs no call to the library
/// system has passed. Whether the material type, the language, and the publisher exist is checked afterwards, against
/// the library system's lists (brief 026, rule 5).
/// </summary>
public sealed class NewTitle
{
    private const int MaximumTextLength = 255;
    private const int ShortIsbnPrefixLength = 9;
    private const int LongIsbnLength = 13;
    private const int ClassMarkDigits = 3;
    private const int MaximumClassMarkDecimals = 8;

    private NewTitle()
    {
    }

    public string Title { get; private init; } = string.Empty;

    public string MaterialTypeId { get; private init; } = string.Empty;

    /// <summary>The ISBN without spaces and hyphens, with an upper-case X.</summary>
    public string? Isbn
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

    public string? Publisher
    {
        get; private init;
    }

    public string? Subject
    {
        get; private init;
    }

    public string? LanguageId
    {
        get; private init;
    }

    public string? Binding
    {
        get; private init;
    }

    /// <summary>
    /// Checks the body, then the fields in the order of the contract's <c>NewTitle</c>, and stops at the first that is
    /// not valid. Every text field is trimmed first (rule 2).
    /// </summary>
    public static bool TryCreate(
        AddTitleRequest request,
        [NotNullWhen(true)] out NewTitle? title,
        [NotNullWhen(false)] out ApplicationErrorDefinition? error) =>
        TryCreate(request, keptBinding: null, out title, out error);

    /// <summary>
    /// Checks the body as <see cref="TryCreate(AddTitleRequest, out NewTitle?, out ApplicationErrorDefinition?)"/>
    /// does, and also accepts <paramref name="keptBinding"/>, the binding that the record holds now, when it is not in
    /// the list (brief 014, rule 2). The kept binding is trimmed before the comparison, so that a value from the data
    /// migration with outer white space can be saved; the trimmed value is written. The binding is the last field checked.
    /// </summary>
    public static bool TryCreate(
        AddTitleRequest request,
        string? keptBinding,
        [NotNullWhen(true)] out NewTitle? title,
        [NotNullWhen(false)] out ApplicationErrorDefinition? error)
    {
        ArgumentNullException.ThrowIfNull(request);
        error = Check(request, keptBinding, out title);
        return error is null;
    }

    private static ApplicationErrorDefinition? Check(AddTitleRequest request, string? keptBinding, out NewTitle? title)
    {
        title = null;
        SubmittedField[] fields =
        [
            request.Title, request.MaterialTypeId, request.Isbn, request.ClassMark, request.Author,
            request.Publisher, request.Subject, request.LanguageId, request.Binding,
        ];
        if (request.IsMalformed || fields.Any(field => field.IsWrongType))
        {
            return TitleErrorDefinitions.InvalidRequest;
        }

        if (!TextFields.TryRequired(request.Title, MaximumTextLength, out var titleText))
        {
            return TitleErrorDefinitions.InvalidTitle;
        }

        if (TextFields.Optional(request.MaterialTypeId) is not { } materialTypeId)
        {
            return TitleErrorDefinitions.InvalidMaterialType;
        }

        if (!TryIsbn(request.Isbn, out var isbn))
        {
            return TitleErrorDefinitions.InvalidIsbn;
        }

        var classMark = TextFields.Optional(request.ClassMark);
        if (classMark is not null && !IsClassMark(classMark))
        {
            return TitleErrorDefinitions.InvalidClassMark;
        }

        if (!TryOptionalText(request.Author, out var author))
        {
            return TitleErrorDefinitions.InvalidAuthor;
        }

        if (!TryOptionalText(request.Publisher, out var publisher))
        {
            return TitleErrorDefinitions.InvalidPublisher;
        }

        if (!TryOptionalText(request.Subject, out var subject))
        {
            return TitleErrorDefinitions.InvalidSubject;
        }

        var languageId = TextFields.Optional(request.LanguageId);

        var binding = TextFields.Optional(request.Binding);
        if (binding is not null
            && !TitleBinding.All.Contains(binding, StringComparer.Ordinal)
            && !string.Equals(binding, keptBinding?.Trim(), StringComparison.Ordinal))
        {
            return TitleErrorDefinitions.InvalidBinding;
        }

        title = new NewTitle
        {
            Title = titleText,
            MaterialTypeId = materialTypeId,
            Isbn = isbn,
            ClassMark = classMark,
            Author = author,
            Publisher = publisher,
            Subject = subject,
            LanguageId = languageId,
            Binding = binding,
        };
        return null;
    }

    /// <summary>
    /// The same title with <paramref name="publisher"/>, which the use case has checked against the publisher list
    /// (brief 026, rule 5).
    /// </summary>
    public NewTitle WithPublisher(string publisher)
    {
        ArgumentNullException.ThrowIfNull(publisher);
        return new NewTitle
        {
            Title = Title,
            MaterialTypeId = MaterialTypeId,
            Isbn = Isbn,
            ClassMark = ClassMark,
            Author = Author,
            Publisher = publisher,
            Subject = Subject,
            LanguageId = LanguageId,
            Binding = Binding,
        };
    }

    private static bool TryOptionalText(SubmittedField field, out string? value)
    {
        value = TextFields.Optional(field);
        return value is null || value.Length <= MaximumTextLength;
    }

    /// <summary>
    /// Absent, or, once every space and hyphen is removed, 13 ASCII digits, or 9 ASCII digits followed by an ASCII
    /// digit or X. A lower-case x becomes X. The check digit is not tested (rule 3).
    /// </summary>
    private static bool TryIsbn(SubmittedField field, out string? value)
    {
        value = null;
        if (TextFields.Optional(field) is not { } trimmed)
        {
            return true;
        }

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
