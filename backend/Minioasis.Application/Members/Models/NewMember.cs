using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Requests;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Minioasis.Application.Members.Models;

/// <summary>
/// The fields of a member to add, after every rule of brief 003, part 3, has passed.
/// </summary>
public sealed class NewMember
{
    private const int MaximumNameLength = 255;
    private const int MaximumMemberTypeLength = 10;
    private const int MaximumGroupLength = 80;
    private const int MaximumIcLength = 32;
    private const int MaximumMobileLength = 32;
    private const int MaximumEmailLength = 254;
    private const int MaximumAddressPartLength = 255;
    private const int MaximumPostcodeLength = 32;
    private const int MaximumNoteLength = 1000;

    private NewMember()
    {
    }

    public string FirstName { get; private init; } = string.Empty;

    public string LastName { get; private init; } = string.Empty;

    public string? ChineseName
    {
        get; private init;
    }

    public DateOnly DateEnrolled
    {
        get; private init;
    }

    public DateOnly ExpiryDate
    {
        get; private init;
    }

    public string MemberTypeId { get; private init; } = string.Empty;

    public string GroupId { get; private init; } = string.Empty;

    public MemberGender Gender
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
    /// Checks the fields in the order of the table of brief 003, part 3, and stops at the first that is not valid.
    /// White space around a text field is removed first; the two dates and the gender are compared exactly.
    /// </summary>
    public static bool TryCreate(
        AddMemberRequest request,
        [NotNullWhen(true)] out NewMember? member,
        [NotNullWhen(false)] out ApplicationErrorDefinition? error)
    {
        ArgumentNullException.ThrowIfNull(request);
        member = null;
        error = Check(request, out var created);
        member = created;
        return error is null;
    }

    private static ApplicationErrorDefinition? Check(AddMemberRequest request, out NewMember? member)
    {
        member = null;
        if (request.IsMalformed)
        {
            return MemberErrorDefinitions.InvalidRequest;
        }

        if (!TryRequiredText(request.FirstName, MaximumNameLength, out var firstName))
        {
            return MemberErrorDefinitions.InvalidFirstName;
        }

        if (!TryRequiredText(request.LastName, MaximumNameLength, out var lastName))
        {
            return MemberErrorDefinitions.InvalidLastName;
        }

        if (!TryOptionalText(request.ChineseName, MaximumNameLength, out var chineseName))
        {
            return MemberErrorDefinitions.InvalidChineseName;
        }

        if (!TryDate(request.DateEnrolled, out var dateEnrolled))
        {
            return MemberErrorDefinitions.InvalidDateEnrolled;
        }

        if (!TryDate(request.ExpiryDate, out var expiryDate) || expiryDate <= dateEnrolled)
        {
            return MemberErrorDefinitions.InvalidExpiryDate;
        }

        if (!TryRequiredText(request.MemberTypeId, MaximumMemberTypeLength, out var memberTypeId))
        {
            return MemberErrorDefinitions.InvalidMemberType;
        }

        if (!TryRequiredText(request.GroupId, MaximumGroupLength, out var groupId))
        {
            return MemberErrorDefinitions.InvalidGroup;
        }

        if (!TryGender(request.Gender, out var gender))
        {
            return MemberErrorDefinitions.InvalidGender;
        }

        if (!TryIc(request.Ic, out var ic))
        {
            return MemberErrorDefinitions.InvalidIc;
        }

        if (!TryRequiredText(request.Mobile, MaximumMobileLength, out var mobile))
        {
            return MemberErrorDefinitions.InvalidMobile;
        }

        if (!TryEmail(request.Email, out var email))
        {
            return MemberErrorDefinitions.InvalidEmail;
        }

        if (!TryOptionalText(request.AddressLine1, MaximumAddressPartLength, out var addressLine1)
            || !TryOptionalText(request.AddressLine2, MaximumAddressPartLength, out var addressLine2)
            || !TryOptionalText(request.City, MaximumAddressPartLength, out var city)
            || !TryOptionalText(request.State, MaximumAddressPartLength, out var state)
            || !TryOptionalText(request.Postcode, MaximumPostcodeLength, out var postcode)
            || !TryOptionalText(request.Country, MaximumAddressPartLength, out var country))
        {
            return MemberErrorDefinitions.InvalidAddress;
        }

        if (!TryOptionalText(request.Note, MaximumNoteLength, out var note) || note?.IndexOfAny(['<', '>']) >= 0)
        {
            return MemberErrorDefinitions.InvalidNote;
        }

        member = new NewMember
        {
            FirstName = firstName,
            LastName = lastName,
            ChineseName = chineseName,
            DateEnrolled = dateEnrolled,
            ExpiryDate = expiryDate,
            MemberTypeId = memberTypeId,
            GroupId = groupId,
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

    /// <summary>A calendar date written exactly as <c>YYYY-MM-DD</c>, with ASCII digits.</summary>
    private static bool TryDate(SubmittedField field, out DateOnly value)
    {
        value = default;
        var text = field.Text;
        return text is { Length: 10 }
            && text[4] == '-'
            && text[7] == '-'
            && text.Where((_, index) => index is not (4 or 7)).All(char.IsAsciiDigit)
            && DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }

    private static bool TryGender(SubmittedField field, out MemberGender value)
    {
        value = field.Text switch
        {
            "male" => MemberGender.Male,
            "female" => MemberGender.Female,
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
