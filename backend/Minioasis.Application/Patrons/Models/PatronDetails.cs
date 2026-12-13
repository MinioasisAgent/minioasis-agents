using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Requests;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The fields of a patron that staff enter and may edit later, after every rule of brief 003, part 3, has passed. The
/// patron type, the registration date, and the expiration date are not among them (brief 028, part 3).
/// </summary>
public sealed class PatronDetails
{
    private const int MaximumNameLength = 255;
    private const int MaximumPatronTypeLength = 10;
    private const int MaximumIcLength = 32;
    private const int MaximumMobileLength = 32;
    private const int MaximumEmailLength = 254;
    private const int MaximumAddressPartLength = 255;
    private const int MaximumPostcodeLength = 32;
    private const int MaximumNoteLength = 1000;

    private PatronDetails()
    {
    }

    public string FirstName { get; private init; } = string.Empty;

    public string LastName { get; private init; } = string.Empty;

    public string? ChineseName
    {
        get; private init;
    }

    public PatronGender Gender
    {
        get; private init;
    }

    /// <summary>The IC without spaces and hyphens, with upper-case letters.</summary>
    public string Ic { get; private init; } = string.Empty;

    public string Mobile { get; private init; } = string.Empty;

    public string? Email
    {
        get; private init;
    }

    public string? AddressLine1
    {
        get; private init;
    }

    public string? AddressLine2
    {
        get; private init;
    }

    public string? City
    {
        get; private init;
    }

    public string? State
    {
        get; private init;
    }

    public string? Postcode
    {
        get; private init;
    }

    public string? Country
    {
        get; private init;
    }

    public string? Note
    {
        get; private init;
    }

    /// <summary>
    /// Checks the fields of an edit in the order of the properties of <c>PatronUpdate</c>, and stops at the first that
    /// is not valid. The patron type of the request is ignored.
    /// </summary>
    public static bool TryCreate(
        AddPatronRequest request,
        [NotNullWhen(true)] out PatronDetails? details,
        [NotNullWhen(false)] out ApplicationErrorDefinition? error)
    {
        ArgumentNullException.ThrowIfNull(request);
        error = Check(request, withPatronType: false, out details, out _);
        return error is null;
    }

    /// <summary>
    /// Checks the fields in the order of the table of brief 003, part 3, and stops at the first that is not valid. The
    /// patron type, which only an add has, is checked after the Chinese name when <paramref name="withPatronType"/> is
    /// true. White space around a text field is removed first; the gender is compared exactly.
    /// </summary>
    internal static ApplicationErrorDefinition? Check(
        AddPatronRequest request,
        bool withPatronType,
        out PatronDetails? details,
        out string patronTypeId)
    {
        details = null;
        patronTypeId = string.Empty;
        if (request.IsMalformed)
        {
            return PatronErrorDefinitions.InvalidRequest;
        }

        if (!TryRequiredText(request.FirstName, MaximumNameLength, out var firstName))
        {
            return PatronErrorDefinitions.InvalidFirstName;
        }

        if (!TryRequiredText(request.LastName, MaximumNameLength, out var lastName))
        {
            return PatronErrorDefinitions.InvalidLastName;
        }

        if (!TryOptionalText(request.ChineseName, MaximumNameLength, out var chineseName))
        {
            return PatronErrorDefinitions.InvalidChineseName;
        }

        if (withPatronType && !TryRequiredText(request.PatronTypeId, MaximumPatronTypeLength, out patronTypeId))
        {
            return PatronErrorDefinitions.InvalidPatronType;
        }

        if (!TryGender(request.Gender, out var gender))
        {
            return PatronErrorDefinitions.InvalidGender;
        }

        if (!TryIc(request.Ic, out var ic))
        {
            return PatronErrorDefinitions.InvalidIc;
        }

        if (!TryRequiredText(request.Mobile, MaximumMobileLength, out var mobile))
        {
            return PatronErrorDefinitions.InvalidMobile;
        }

        if (!TryEmail(request.Email, out var email))
        {
            return PatronErrorDefinitions.InvalidEmail;
        }

        if (!TryOptionalText(request.AddressLine1, MaximumAddressPartLength, out var addressLine1)
            || !TryOptionalText(request.AddressLine2, MaximumAddressPartLength, out var addressLine2)
            || !TryOptionalText(request.City, MaximumAddressPartLength, out var city)
            || !TryOptionalText(request.State, MaximumAddressPartLength, out var state)
            || !TryOptionalText(request.Postcode, MaximumPostcodeLength, out var postcode)
            || !TryOptionalText(request.Country, MaximumAddressPartLength, out var country))
        {
            return PatronErrorDefinitions.InvalidAddress;
        }

        if (!TryOptionalText(request.Note, MaximumNoteLength, out var note) || note?.IndexOfAny(['<', '>']) >= 0)
        {
            return PatronErrorDefinitions.InvalidNote;
        }

        details = new PatronDetails
        {
            FirstName = firstName,
            LastName = lastName,
            ChineseName = chineseName,
            Gender = gender,
            Ic = ic,
            Mobile = mobile,
            Email = email,
            AddressLine1 = addressLine1,
            AddressLine2 = addressLine2,
            City = city,
            State = state,
            Postcode = postcode,
            Country = country,
            Note = note,
        };
        return null;
    }

    /// <summary>A text of 1 to <paramref name="maximum"/> characters after the white space around it is removed.</summary>
    private static bool TryRequiredText(SubmittedField field, int maximum, out string value)
    {
        value = field.Text?.Trim() ?? string.Empty;
        return value.Length >= 1 && value.Length <= maximum;
    }

    /// <summary>
    /// Absent (missing, null, or empty after the white space around it is removed), or a text of at most
    /// <paramref name="maximum"/> characters. A value of the wrong type is never valid.
    /// </summary>
    private static bool TryOptionalText(SubmittedField field, int maximum, out string? value)
    {
        var trimmed = field.Text?.Trim();
        value = string.IsNullOrEmpty(trimmed) ? null : trimmed;
        return !field.IsWrongType && (value is null || value.Length <= maximum);
    }

    private static bool TryGender(SubmittedField field, out PatronGender value)
    {
        value = field.Text switch
        {
            "male" => PatronGender.Male,
            "female" => PatronGender.Female,
            _ => default,
        };
        return value != default;
    }

    /// <summary>
    /// Removes the white space around the IC and every space and hyphen in it, and makes its ASCII letters upper case.
    /// The result must have 1 to 32 characters, each an ASCII letter or digit. Only ASCII letters are made upper case,
    /// so that no other character can become an ASCII letter, as the dotless i would.
    /// </summary>
    private static bool TryIc(SubmittedField field, out string value)
    {
        value = string.Concat((field.Text?.Trim() ?? string.Empty)
            .Where(character => character is not (' ' or '-'))
            .Select(character => char.IsAsciiLetterLower(character) ? char.ToUpperInvariant(character) : character));
        return value.Length >= 1 && value.Length <= MaximumIcLength && value.All(char.IsAsciiLetterOrDigit);
    }

    /// <summary>
    /// Absent, or at most 254 characters with no white space and exactly one @, which is neither the first nor the
    /// last character.
    /// </summary>
    private static bool TryEmail(SubmittedField field, out string? value)
    {
        if (!TryOptionalText(field, MaximumEmailLength, out value))
        {
            return false;
        }

        if (value is null)
        {
            return true;
        }

        var at = value.IndexOf('@', StringComparison.Ordinal);
        return !value.Any(char.IsWhiteSpace)
            && at > 0
            && at < value.Length - 1
            && value.IndexOf('@', at + 1) < 0;
    }
}
