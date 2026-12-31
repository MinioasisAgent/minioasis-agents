using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Memberships.UseCases;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Adds a patron (brief 003, part 3): checks every field, then the patron type against Koha's list, calculates the
/// membership from the type's length (brief 028, rules 1 and 2), creates the patron with the type's fee as the fee paid
/// (brief 029, rule 11), and records the deposit and the payment of the enrolment fee and the deposit when the patron
/// type has them (brief 060, rule 2).
/// </summary>
public sealed class AddPatronUseCase(
    IListPatronCategoriesGateway categories,
    IAddPatronGateway patrons,
    IPatronAccountGateway accounts,
    LibraryCalendar calendar) : IUseCase<AddPatronRequest, AddPatronResponse>
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<AddPatronResponse>> ExecuteAsync(
        AddPatronRequest request,
        CancellationToken cancellationToken)
    {
        if (!NewPatron.TryCreate(request, out var patron, out var invalid))
        {
            return Failure(invalid);
        }

        var categoryList = await categories.ListPatronCategoriesAsync(cancellationToken);
        var patronType = PatronListRules.PatronTypes(categoryList)
            .FirstOrDefault(category => string.Equals(category.Code, patron.PatronTypeId, StringComparison.Ordinal));
        if (patronType is null)
        {
            return Failure(PatronErrorDefinitions.InvalidPatronType);
        }

        var membership = PatronMembership.StartingOn(calendar.Today(), patronType.MembershipMonths);
        if (membership is null)
        {
            return Failure(PatronErrorDefinitions.UnusableMembershipLength);
        }

        var created = await patrons.AddPatronAsync(patron, membership, MembershipRules.PaidToday(patronType), cancellationToken);
        if (!created.IsAdded)
        {
            return Failure(created.Outcome switch
            {
                AddPatronOutcome.IdNumberAlreadyRegistered => PatronErrorDefinitions.IdNumberAlreadyRegistered,
                _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {created.Outcome}."),
            });
        }

        var (payment, stoppedAt) = await RecordMoneyAsync(created.Patron.Id, patronType, cancellationToken);
        return ApplicationResult<AddPatronResponse>.Success(new AddPatronResponse(
            created.Patron.Id.ToString(),
            created.Patron.CardNumber,
            created.Patron.FirstName,
            created.Patron.LastName,
            patronType.EnrolmentFee,
            payment,
            patronType.DepositOrZero,
            stoppedAt));
    }

    /// <summary>
    /// Brief 060, rule 2: the <c>DEPOSIT</c> charge, and then one payment that names it and the charge of the enrolment
    /// fee. Koha creates the fee's charge with the patron, so the patron's charges are read to find it. The patron
    /// exists by then, so a failure does not fail the add: the answer names the step that failed, and no further write
    /// is made (part 5).
    /// </summary>
    private async Task<(EnrolmentFeePayment Payment, MoneyStep? StoppedAt)> RecordMoneyAsync(
        PatronId patronId,
        PatronCategory patronType,
        CancellationToken cancellationToken)
    {
        if (patronType.EnrolmentFee <= 0m && patronType.DepositOrZero <= 0)
        {
            return (EnrolmentFeePayment.None, null);
        }

        if (patronType.DepositOrZero > 0)
        {
            try
            {
                await accounts.AddChargeAsync(patronId, DebitTypes.Deposit, patronType.DepositOrZero, note: null, cancellationToken);
            }
            catch (KohaFailedException)
            {
                return (EnrolmentFeePayment.NotConfirmed, MoneyStep.Deposit);
            }
        }

        IReadOnlyList<AccountCharge> owed;
        try
        {
            owed = await accounts.ListOwedChargesAsync(patronId, cancellationToken);
        }
        catch (KohaFailedException)
        {
            return (EnrolmentFeePayment.NotConfirmed, MoneyStep.Payment);
        }

        var charges = owed.Where(charge => charge.DebitType is DebitTypes.Enrolment or DebitTypes.Deposit).ToList();
        var payment = await patrons.RecordEnrolmentFeePaymentAsync(
            patronId,
            charges.Sum(charge => charge.Owed),
            [.. charges.Select(charge => charge.Id)],
            cancellationToken);
        return (payment, payment == EnrolmentFeePayment.Recorded ? null : MoneyStep.Payment);
    }

    private static ApplicationResult<AddPatronResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<AddPatronResponse>.Failure(new ApplicationError(definition, NoMetadata));
}
