using Minioasis.Application.Deposits.UseCases;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// Records the money of an upgrade or a renewal after the membership has changed (brief 060, rules 2 to 4): the
/// <c>DEPOSIT</c> charge of a higher deposit, then one payment that names this charge and the fee's, and last, for a
/// lower deposit, the hand-back.
/// </summary>
public sealed class MembershipSettlement(IPatronAccountGateway accounts, DepositWithdrawal withdrawal)
{
    /// <summary>The state of the payment while it is not recorded: "none" when neither a fee nor a deposit is collected.</summary>
    internal static MembershipPayment BeforePayment(decimal fee, decimal depositDifference) =>
        fee > 0m || depositDifference > 0m ? MembershipPayment.NotConfirmed : MembershipPayment.None;

    /// <summary>
    /// Makes the writes, and returns the state of the payment and the step at which a write failed, or <c>null</c> when
    /// every write succeeded. After a write fails, no further write is made (part 5).
    /// </summary>
    /// <param name="feeCharge">The number of the fee's charge, or <c>null</c> when <paramref name="fee"/> is 0.</param>
    /// <param name="depositDifference">Above 0, the deposit to collect; below 0, the deposit to hand back.</param>
    internal async Task<(MembershipPayment Payment, MoneyStep? StoppedAt)> SettleAsync(
        PatronId patronId,
        int? feeCharge,
        decimal fee,
        decimal depositDifference,
        CancellationToken cancellationToken)
    {
        var payment = BeforePayment(fee, depositDifference);
        List<int> charges = feeCharge is { } charge ? [charge] : [];
        if (depositDifference > 0m)
        {
            try
            {
                charges.Add(await accounts.AddChargeAsync(patronId, DebitTypes.Deposit, depositDifference, note: null, cancellationToken));
            }
            catch (KohaFailedException)
            {
                return (payment, MoneyStep.Deposit);
            }
        }

        if (charges.Count > 0)
        {
            try
            {
                await accounts.PayChargesAsync(patronId, fee + Math.Max(depositDifference, 0m), charges, cancellationToken);
            }
            catch (KohaFailedException)
            {
                return (payment, MoneyStep.Payment);
            }

            payment = MembershipPayment.Recorded;
        }

        if (depositDifference < 0m)
        {
            try
            {
                await withdrawal.HandBackAsync(patronId, -depositDifference, cancellationToken);
            }
            catch (KohaFailedException)
            {
                return (payment, MoneyStep.Deposit);
            }
        }

        return (payment, null);
    }
}
