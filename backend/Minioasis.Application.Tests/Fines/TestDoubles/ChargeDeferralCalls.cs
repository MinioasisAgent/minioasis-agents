using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.Responses;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Fines.TestDoubles;

/// <summary>
/// Defers a charge or undoes its deferral through the real use cases and their shared reads, with Koha replaced, and
/// checks a failed answer. The tests of both use cases and of their shared reads use it.
/// </summary>
internal static class ChargeDeferralCalls
{
    public static Task<ApplicationResult<FinesRecordedResponse>> DeferAsync(
        FakePatronAccountGateway account,
        FakePatronMarkGateway marks,
        string patronId,
        string chargeId,
        IReadOnlyList<PatronDeferral>? deferrals = null) =>
        new DeferChargeUseCase(Reader(account, deferrals), marks)
            .ExecuteAsync(new ChargeDeferralRequest(patronId, chargeId), TestContext.Current.CancellationToken);

    public static Task<ApplicationResult<FinesRecordedResponse>> UndeferAsync(
        FakePatronAccountGateway account,
        FakePatronMarkGateway marks,
        string patronId,
        string chargeId,
        IReadOnlyList<PatronDeferral>? deferrals = null) =>
        new UndeferChargeUseCase(Reader(account, deferrals), marks)
            .ExecuteAsync(new ChargeDeferralRequest(patronId, chargeId), TestContext.Current.CancellationToken);

    public static void AssertError(ApplicationResult<FinesRecordedResponse> result, ApplicationErrorDefinition expected, string operation)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(expected, result.Error!.Definition);
        Assert.Equal(operation, result.Error.Operation);
    }

    private static DeferralChargeReader Reader(FakePatronAccountGateway account, IReadOnlyList<PatronDeferral>? deferrals) =>
        new(new FinesPatronReader(FinesPatrons.Patron(deferrals: deferrals), FinesPatrons.Categories()), account);
}
