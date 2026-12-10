using Minioasis.Application.Returns.Errors;
using Minioasis.Application.Returns.Outcomes;
using Minioasis.Application.Returns.Requests;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Returns.Results;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Returns.TestDoubles;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Returns.UseCases;

public sealed class ListRecentReturnsUseCaseTests
{
    [Fact]
    public async Task Rule_016_6_asks_koha_for_the_page_and_returns_its_total_and_its_loans_in_kohas_order()
    {
        var loans = Enumerable.Range(1, 3).Select(number => ReturnRecords.Loan(number.ToString(CultureInfo.InvariantCulture), ReturnRecords.Patron())).ToList();
        var gateway = new FakeListRecentReturnsGateway(ListRecentReturnsGatewayResult.Listed(57, loans));

        var result = await ExecuteAsync(gateway, "3", "25");

        Assert.True(result.IsSuccess);
        Assert.Equal((3, 25), (gateway.LastPage!.Number, gateway.LastPage.Size));
        Assert.Equal(57, result.Value.Total);
        Assert.Equal(["1", "2", "3"], result.Value.Returns.Select(item => item.Barcode));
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

    [Theory]
    [InlineData(null, "20")]
    [InlineData("1", null)]
    [InlineData("0", "20")]
    [InlineData("1", "0")]
    [InlineData("1", "101")]
    [InlineData("one", "20")]
    [InlineData("1.5", "20")]
    public async Task Rule_016_6_refuses_an_invalid_page_without_calling_koha(string? page, string? pageSize)
    {
        var gateway = new FakeListRecentReturnsGateway(ListRecentReturnsGatewayResult.Listed(0, []));

        var result = await ExecuteAsync(gateway, page, pageSize);

        Assert.Same(ReturnErrorDefinitions.InvalidPage, result.Error!.Definition);
        Assert.Equal("returns.list", result.Error.Operation);
        Assert.Equal(0, gateway.Calls);
    }

    [Fact]
    public async Task Rule_008_6_a_loan_whose_book_and_patron_koha_no_longer_holds_has_nulls()
    {
        var gateway = new FakeListRecentReturnsGateway(ListRecentReturnsGatewayResult.Listed(
            1,
            [
                new(null, null, null, ReturnRecords.At("2026-12-08T10:15:00+08:00"), ReturnRecords.At("2026-12-20T23:59:00+08:00"), null),
            ]));

        var result = await ExecuteAsync(gateway, "1", "20");

        var item = Assert.Single(result.Value!.Returns);
        Assert.Equal((null, null, null, null), (item.BibliographicRecordId, item.Barcode, item.Title, item.Patron));
    }

    [Fact]
    public async Task A_page_past_the_end_has_no_returns_and_the_true_total()
    {
        var gateway = new FakeListRecentReturnsGateway(ListRecentReturnsGatewayResult.Listed(12, []));

        var result = await ExecuteAsync(gateway, "5", "20");

        Assert.Equal(12, result.Value!.Total);
        Assert.Empty(result.Value.Returns);
    }

    [Theory]
    [InlineData(ListRecentReturnsOutcome.AuthenticationFailed)]
    [InlineData(ListRecentReturnsOutcome.InvalidResponse)]
    [InlineData(ListRecentReturnsOutcome.Unavailable)]
    public async Task A_failure_of_koha_is_the_masked_failure_of_brief_001(ListRecentReturnsOutcome outcome)
    {
        var gateway = new FakeListRecentReturnsGateway(ListRecentReturnsGatewayResult.Failed(outcome));

        var result = await ExecuteAsync(gateway, "1", "20");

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

    private static Task<ApplicationResult<RecentReturnsResponse>> ExecuteAsync(
        FakeListRecentReturnsGateway gateway,
        string? page,
        string? pageSize) =>
        new ListRecentReturnsUseCase(gateway).ExecuteAsync(
            new ListRecentReturnsRequest(page, pageSize),
            TestContext.Current.CancellationToken);
}
