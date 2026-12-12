using Minioasis.Application.Shared.Requests;

namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The input to add patron: the fields of the form as the client sent them, not yet validated. A request whose body
/// could not be read as a JSON object is <see cref="Malformed"/>.
/// </summary>
public sealed record AddPatronRequest
{
    /// <summary>The body is not a JSON object, or its content type is not JSON.</summary>
    public static AddPatronRequest Malformed { get; } = new() { IsMalformed = true };

    public bool IsMalformed
    {
        get; init;
    }

    public SubmittedField FirstName { get; init; } = SubmittedField.Absent;

    public SubmittedField LastName { get; init; } = SubmittedField.Absent;

    public SubmittedField ChineseName { get; init; } = SubmittedField.Absent;

    public SubmittedField DateEnrolled { get; init; } = SubmittedField.Absent;

    public SubmittedField ExpiryDate { get; init; } = SubmittedField.Absent;

    public SubmittedField PatronTypeId { get; init; } = SubmittedField.Absent;

    public SubmittedField GroupId { get; init; } = SubmittedField.Absent;

    public SubmittedField Gender { get; init; } = SubmittedField.Absent;

    public SubmittedField Ic { get; init; } = SubmittedField.Absent;

    public SubmittedField Mobile { get; init; } = SubmittedField.Absent;

    public SubmittedField Email { get; init; } = SubmittedField.Absent;

    public SubmittedField AddressLine1 { get; init; } = SubmittedField.Absent;

    public SubmittedField AddressLine2 { get; init; } = SubmittedField.Absent;

    public SubmittedField City { get; init; } = SubmittedField.Absent;

    public SubmittedField State { get; init; } = SubmittedField.Absent;

    public SubmittedField Postcode { get; init; } = SubmittedField.Absent;

    public SubmittedField Country { get; init; } = SubmittedField.Absent;

    public SubmittedField Note { get; init; } = SubmittedField.Absent;
}
