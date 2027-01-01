using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Tests.Patrons.TestDoubles;

namespace Minioasis.Application.Tests.Fines.TestDoubles;

/// <summary>
/// The reads of rule 1: a patron of the category <c>M3</c>, and the categories <c>M3</c>, <c>M8</c> with a higher
/// deposit, and the staff category <c>S</c>.
/// </summary>
internal static class FinesPatrons
{
    public static FakeGetPatronGateway Patron(string category = "M3", string? bookedCategory = null, PatronTermination? termination = null) =>
        new(new GetPatronResponse(
            "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", category, PatronGender.Female,
            null, null, null, null, null, null, null, null, null, null, Expired: false, NextPatronTypeId: bookedCategory, Termination: termination));

    public static FakeGetPatronGateway Missing() => new((GetPatronResponse?)null);

    public static FakeListPatronCategoriesGateway Categories() =>
        new(
            new PatronCategory("M3", "Member", 0m, IsStaff: false, Deposit: 50),
            new PatronCategory("M8", "Large member", 0m, IsStaff: false, Deposit: 80),
            new PatronCategory("S", "Staff", 0m, IsStaff: true));
}
