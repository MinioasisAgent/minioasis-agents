using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// Builds the failure of a membership operation. "Patron not found" names the patron number in its detail (brief 003,
/// part 3); <c>membership.type_booked</c> names the booked type and its day.
/// </summary>
internal static class MembershipFailure
{
    public static ApplicationResult<TResponse> Of<TResponse>(
        ApplicationErrorDefinition definition,
        string operation,
        PatronId? patronId = null)
        where TResponse : class
    {
        var metadata = new Dictionary<string, string>();
        if (definition == PatronErrorDefinitions.NotFound && patronId is not null)
        {
            metadata["id"] = patronId.ToString();
        }

        return ApplicationResult<TResponse>.Failure(new ApplicationError(definition, operation, metadata));
    }

    public static ApplicationResult<TResponse> TypeBooked<TResponse>(string typeName, DateOnly from, string operation)
        where TResponse : class =>
        ApplicationResult<TResponse>.Failure(new ApplicationError(
            Errors.MembershipErrorDefinitions.TypeBooked,
            operation,
            new Dictionary<string, string> { ["type"] = typeName, ["date"] = MembershipRules.Format(from) }));
}
