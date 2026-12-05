using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Members.UseCases;

/// <summary>
/// The errors that the add and the change of a member type share (brief 004, part 3): the public code of each part of
/// the request that is not valid, and the error of a failed write.
/// </summary>
internal static class MemberTypeRules
{
    public static ApplicationErrorDefinition ErrorOf(MemberTypeField field) => field switch
    {
        MemberTypeField.Body => MemberTypeErrorDefinitions.InvalidRequest,
        MemberTypeField.Name => MemberTypeErrorDefinitions.InvalidName,
        MemberTypeField.BookLimit => MemberTypeErrorDefinitions.InvalidBookLimit,
        MemberTypeField.EnrolmentFee => MemberTypeErrorDefinitions.InvalidEnrolmentFee,
        MemberTypeField.MembershipMonths => MemberTypeErrorDefinitions.InvalidMembershipMonths,
        MemberTypeField.LoanDays => MemberTypeErrorDefinitions.InvalidLoanDays,
        MemberTypeField.Renewals => MemberTypeErrorDefinitions.InvalidRenewals,
        MemberTypeField.RenewalDays => MemberTypeErrorDefinitions.InvalidRenewalDays,
        MemberTypeField.FinePerDay => MemberTypeErrorDefinitions.InvalidFinePerDay,
        _ => throw new InvalidOperationException($"The field {field} has no error."),
    };

    public static ApplicationErrorDefinition ErrorOf(MemberTypeWriteOutcome outcome) => outcome switch
    {
        MemberTypeWriteOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        MemberTypeWriteOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        MemberTypeWriteOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {outcome}."),
    };
}
