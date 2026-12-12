using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using System.Globalization;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// The rules that the fines operations share (brief 022, part 3): rounding, the kinds of rule 8, the deferrals of brief
/// 030, rule 5, and the error of a failed gateway call.
/// </summary>
internal static class FinesRules
{
    /// <summary>An amount rounded to two decimal places, halves away from zero (rule 2).</summary>
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary>An amount as staff see it: two decimal places and no currency sign (part 2).</summary>
    public static string Format(decimal amount) => Round(amount).ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>The kind of a charge, from Koha's debit type (rule 8; brief 029, decision 4).</summary>
    public static string ChargeKind(string? debitType) => debitType switch
    {
        "OVERDUE" => "overdue",
        "LOST" => "lost",
        "ACCOUNT" => "enrolment",
        "ACCOUNT_RENEW" => "membership_renewal",
        "UPGRADE" => "membership_upgrade",
        "PROCESSING" => "processing",
        not null when debitType.StartsWith("RENT", StringComparison.Ordinal) => "rental",
        _ => "other",
    };

    /// <summary>The kind of a credit, from Koha's credit type (rule 8).</summary>
    public static string CreditKind(string? creditType) => creditType switch
    {
        "PAYMENT" => "payment",
        "WRITEOFF" or "FORGIVEN" => "waiver",
        _ => "other",
    };

    /// <summary>
    /// Brief 030, rule 5: a charge is deferred when it still owes something and one of the patron's attributes
    /// <c>DEFERRED</c> names it. A value that names a settled charge is ignored.
    /// </summary>
    public static bool IsDeferred(GetPatronResponse patron, int chargeId, decimal owed) =>
        Round(owed) > 0m && (patron.Deferrals ?? []).Any(deferral => deferral.ChargeId == chargeId);

    /// <summary>
    /// Brief 030, step 7: the owed amounts of the patron's deferred charges, not rounded. A value that names a settled
    /// charge, or a charge of another patron, names none of the account's owed charges and is ignored.
    /// </summary>
    public static decimal DeferredOwed(GetPatronResponse patron, PatronAccount account) =>
        (patron.Deferrals ?? [])
            .Select(deferral => deferral.ChargeId)
            .Distinct()
            .Sum(chargeId => account.OwedCharges.TryGetValue(chargeId, out var owed) && owed > 0m ? owed : 0m);

    public static ApplicationErrorDefinition ErrorOf(FinesGatewayOutcome outcome) => outcome switch
    {
        FinesGatewayOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        FinesGatewayOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        FinesGatewayOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unexpected outcome {outcome}."),
    };
}
