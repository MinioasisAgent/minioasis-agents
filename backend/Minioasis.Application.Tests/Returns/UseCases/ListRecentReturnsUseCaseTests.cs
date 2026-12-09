using Minioasis.Application.Returns.Outcomes;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Returns.Results;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Tests.Returns.TestDoubles;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Returns.UseCases;

public sealed class ListRecentReturnsUseCaseTests
{
    [Fact]
    public async Task Rule_008_6_keeps_kohas_order_and_returns_at_most_20_loans()
    {
        var loans = Enumerable.Range(1, 25).Select(number => ReturnRecords.Loan(number.ToString(CultureInfo.InvariantCulture), ReturnRecords.Patron())).ToList();
        var gateway = new FakeListRecentReturnsGateway(ListRecentReturnsGatewayResult.Listed(loans));

        var result = await new ListRecentReturnsUseCase(gateway).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(Enumerable.Range(1, 20).Select(number => number.ToString(CultureInfo.InvariantCulture)), result.Value.Returns.Select(item => item.Barcode));
        Assert.Equal(
            new RecentReturnResponse(
                "12",
                "1",
                "The Little Prince",
                ReturnRecords.At("2026-12-08T10:15:00+08:00"),
                ReturnRecords.At("2026-12-20T23:59:00+08:00"),
                new ReturnPersonResponse("42", "1043", "Mei Ling Tan")),
            result.Value.Returns[0]);
    }

    [Fact]
    public async Task Rule_008_6_a_loan_whose_book_and_member_koha_no_longer_holds_has_nulls()
    {
        var gateway = new FakeListRecentReturnsGateway(ListRecentReturnsGatewayResult.Listed(
        [
            new(null, null, null, ReturnRecords.At("2026-12-08T10:15:00+08:00"), ReturnRecords.At("2026-12-20T23:59:00+08:00"), null),
        ]));

        var result = await new ListRecentReturnsUseCase(gateway).ExecuteAsync(TestContext.Current.CancellationToken);

        var item = Assert.Single(result.Value!.Returns);
        Assert.Equal((null, null, null, null), (item.BibliographicRecordId, item.Barcode, item.Title, item.Member));
    }

    [Fact]
    public async Task Returns_an_empty_list_when_koha_holds_no_returned_loan()
    {
        var gateway = new FakeListRecentReturnsGateway(ListRecentReturnsGatewayResult.Listed([]));

        var result = await new ListRecentReturnsUseCase(gateway).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Empty(result.Value!.Returns);
    }

    [Theory]
    [InlineData(ListRecentReturnsOutcome.AuthenticationFailed)]
    [InlineData(ListRecentReturnsOutcome.InvalidResponse)]
    [InlineData(ListRecentReturnsOutcome.Unavailable)]
    public async Task A_failure_of_koha_is_the_masked_failure_of_brief_001(ListRecentReturnsOutcome outcome)
    {
        var gateway = new FakeListRecentReturnsGateway(ListRecentReturnsGatewayResult.Failed(outcome));

        var result = await new ListRecentReturnsUseCase(gateway).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Same(
            outcome switch
            {
                ListRecentReturnsOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
                ListRecentReturnsOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
                _ => KohaErrorDefinitions.Unavailable,
            },
            result.Error.Definition);
    }
}
