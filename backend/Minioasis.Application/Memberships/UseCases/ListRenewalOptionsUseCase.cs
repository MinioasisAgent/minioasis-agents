using Minioasis.Application.Memberships.Errors;
using Minioasis.Application.Memberships.Requests;
using Minioasis.Application.Memberships.Responses;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// Lists the renewal of a patron's membership with each usable patron type (brief 029, part 2, step 4, and rules 6 and
/// 8), each with the deposit difference of brief 030, rule 9. Writes nothing.
/// </summary>
public sealed class ListRenewalOptionsUseCase(MembershipReader reader, LibraryCalendar calendar) : IUseCase<MembershipOptionsRequest, RenewalOptionsResponse>
{
    public async Task<ApplicationResult<RenewalOptionsResponse>> ExecuteAsync(
        MembershipOptionsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!PatronId.TryCreate(request.PatronId, out var patronId))
        {
            return MembershipFailure.Of<RenewalOptionsResponse>(PatronErrorDefinitions.InvalidIdentifier, MembershipOperationNames.ListRenewalOptions);
        }

        var (context, error) = await reader.ReadAsync(patronId, cancellationToken);
        if (error is not null)
        {
            return MembershipFailure.Of<RenewalOptionsResponse>(error, MembershipOperationNames.ListRenewalOptions, patronId);
        }

        var membership = context!.Membership;
        var today = calendar.Today();
        var term = RenewalTerm.Of(membership, today);
        List<RenewalOptionResponse> options =
        [
            .. context.PatronTypes
                .Select(type => (Type: type, Membership: PatronMembership.StartingOn(term.Start, type.MembershipMonths)))
                .Where(entry => entry.Membership is not null)
                .Select(entry => new RenewalOptionResponse(
                    entry.Type.Code,
                    MembershipRules.Name(entry.Type),
                    term.Start,
                    entry.Membership!.ExpiryDate,
                    MembershipRules.Round(entry.Type.EnrolmentFee),
                    term.TypeChangesOn(entry.Type.Code),
                    MembershipRules.RenewalDepositDifference(context.CurrentType, entry.Type, membership.IsTerminated))),
        ];
        return ApplicationResult<RenewalOptionsResponse>.Success(new RenewalOptionsResponse(
            membership.Booking?.PatronTypeId ?? membership.CategoryCode,
            options));
    }
}
