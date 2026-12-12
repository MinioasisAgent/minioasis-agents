using Minioasis.Application.Loans.Models;
using Minioasis.Koha.Tests.Loans.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Tests.Renewals.TestDoubles;

/// <summary>
/// Koha's answers to <c>renewCheckout</c>, shaped as the test Koha (26.11, 2026-12-11) sends them.
/// </summary>
internal static class KohaRenewals
{
    public static LoanId Loan(int value) =>
        LoanId.TryCreate(value, out var loanId) ? loanId : throw new ArgumentOutOfRangeException(nameof(value));

    /// <summary>The 201 of a renewal: the checkout with its new due date and renewal count.</summary>
    public static HttpResponseMessage Renewed(string dueDate = "2027-01-08T23:59:00+08:00", int renewals = 1)
    {
        var checkout = KohaLoans.Checkout(dueDate: dueDate);
        checkout["checkout_id"] = 215;
        checkout["renewals_count"] = renewals;
        checkout["last_renewed_date"] = "2026-12-11T10:30:38+08:00";
        return KohaLoans.Created(checkout);
    }

    /// <summary>Koha's refusal of a renewal, as <c>Koha/REST/V1/Checkouts.pm</c> writes it.</summary>
    public static HttpResponseMessage Refusal(string code) =>
        KohaResponses.Json(
            HttpStatusCode.Forbidden,
            new JsonObject { ["error"] = $"Renewal not authorized ({code})", ["error_code"] = code }.ToJsonString());

    /// <summary>Koha's answer for a checkout that does not exist, such as one that was returned.</summary>
    public static HttpResponseMessage CheckoutNotFound() =>
        KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Checkout not found","error_code":"not_found"}""");
}
