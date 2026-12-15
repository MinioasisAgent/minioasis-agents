using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Tests.Fines.TestDoubles;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

/// <summary>
/// The reads of brief 036, rule 2, besides the patron: the category <c>M3</c> with <paramref name="deposit"/>, an
/// account with <paramref name="balance"/>, and the fine so far of late books, by default without any loan.
/// </summary>
internal static class PatronStandings
{
    public static PatronStanding Of(
        decimal balance = 0m,
        int? deposit = 50,
        FakePatronAccountGateway? accounts = null,
        LateFinesSoFarReader? lateFines = null)
    {
        accounts ??= new FakePatronAccountGateway();
        accounts.Account = FinesGatewayResult<PatronAccount>.Read(
            FakePatronAccountGateway.AccountOf(Math.Max(balance, 0m), Math.Max(-balance, 0m), balance));
        return new PatronStanding(
            new FakeListPatronCategoriesGateway(new PatronCategory("M3", "Member", 0m, IsStaff: false, 12, deposit)),
            accounts,
            lateFines ?? LateFinesReaders.Of());
    }
}
