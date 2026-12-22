using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// The rules that the add, the change, and the list of patron types share: the public code of each part of the request
/// that is not valid (brief 004, part 3), the fine cap of a type (brief 051, rule 1), and its price limit (rule 2).
/// </summary>
internal static class PatronTypeRules
{
    /// <summary>
    /// The fine cap of a type: the deposit divided by the book limit, rounded up to whole cents, or null when the
    /// deposit is not above 0, when the book limit is 0, or when there is no usable book limit (brief 051, rule 1, and
    /// decision 6).
    /// </summary>
    public static decimal? FineCap(int deposit, int? bookLimit) =>
        deposit > 0 && bookLimit is > 0 and var limit ? decimal.Ceiling(deposit * 100m / limit) / 100m : null;

    /// <summary>
    /// The price limit of a type: true, so that Koha stops each late fine at the copy's price, when the deposit is not
    /// above 0 or the book limit is 0, so that the type has no fine cap, and false otherwise (brief 051, rules 2 and 3,
    /// and decisions 3 and 7). The add and the change pass the book limit of the request. The list passes the book
    /// limit that Koha holds, which is null when Koha holds no usable one. Rule 3 names only a held book limit of 0, so
    /// for a null book limit the deposit alone decides.
    /// </summary>
    public static bool FineStopsAtPrice(int deposit, int? bookLimit) => deposit <= 0 || bookLimit == 0;

    public static ApplicationErrorDefinition ErrorOf(PatronTypeField field) => field switch
    {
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
}
