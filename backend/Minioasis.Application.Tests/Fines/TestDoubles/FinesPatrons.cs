using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Tests.Patrons.TestDoubles;

namespace Minioasis.Application.Tests.Fines.TestDoubles;

/// <summary>The reads of rule 1: a patron of the category <c>M3</c>, and the categories <c>M3</c> and the staff category <c>S</c>.</summary>
internal static class FinesPatrons
{
    /// <param name="deferrals">The patron's attributes <c>DEFERRED</c> (brief 030, rule 5).</param>
    public static FakeGetPatronGateway Patron(string category = "M3", IReadOnlyList<PatronDeferral>? deferrals = null) =>
        new(GetPatronGatewayResult.Found(new GetPatronResponse(
            "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", category, PatronGender.Female,
            null, null, null, null, null, null, null, null, null, null, Expired: false, Deferrals: deferrals ?? [])));

    public static FakeGetPatronGateway Missing() => new(GetPatronGatewayResult.Failed(GetPatronOutcome.NotFound));

    public static FakeListPatronCategoriesGateway Categories() =>
        new(new PatronCategory("M3", "Member", 0m, IsStaff: false), new PatronCategory("S", "Staff", 0m, IsStaff: true));
}
