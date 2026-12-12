using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// The errors that the add and the change of a patron type share (brief 004, part 3): the public code of each part of
/// the request that is not valid, and the error of a failed write.
/// </summary>
internal static class PatronTypeRules
{
    public static ApplicationErrorDefinition ErrorOf(PatronTypeField field) => field switch
    {
        PatronTypeField.Body => PatronTypeErrorDefinitions.InvalidRequest,
        PatronTypeField.Name => PatronTypeErrorDefinitions.InvalidName,
        PatronTypeField.BookLimit => PatronTypeErrorDefinitions.InvalidBookLimit,
        PatronTypeField.EnrolmentFee => PatronTypeErrorDefinitions.InvalidEnrolmentFee,
        PatronTypeField.MembershipMonths => PatronTypeErrorDefinitions.InvalidMembershipMonths,
        PatronTypeField.LoanDays => PatronTypeErrorDefinitions.InvalidLoanDays,
        PatronTypeField.Renewals => PatronTypeErrorDefinitions.InvalidRenewals,
        PatronTypeField.RenewalDays => PatronTypeErrorDefinitions.InvalidRenewalDays,
        PatronTypeField.FinePerDay => PatronTypeErrorDefinitions.InvalidFinePerDay,
        PatronTypeField.ReservationsAllowed => PatronTypeErrorDefinitions.InvalidReservations,
        PatronTypeField.PickupDays => PatronTypeErrorDefinitions.InvalidPickupDays,
        PatronTypeField.Deposit => PatronTypeErrorDefinitions.InvalidDeposit,
        _ => throw new InvalidOperationException($"The field {field} has no error."),
    };

    public static ApplicationErrorDefinition ErrorOf(PatronTypeWriteOutcome outcome) => outcome switch
    {
        PatronTypeWriteOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        PatronTypeWriteOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        PatronTypeWriteOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {outcome}."),
    };
}
