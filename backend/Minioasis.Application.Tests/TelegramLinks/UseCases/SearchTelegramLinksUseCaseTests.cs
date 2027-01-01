using Minioasis.Application.History.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.TelegramLinks.Errors;
using Minioasis.Application.TelegramLinks.Models;
using Minioasis.Application.TelegramLinks.Requests;
using Minioasis.Application.TelegramLinks.Responses;
using Minioasis.Application.TelegramLinks.UseCases;
using Minioasis.Application.Tests.History.TestDoubles;
using Minioasis.Application.Tests.TelegramLinks.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.TelegramLinks.UseCases;

public sealed class SearchTelegramLinksUseCaseTests
{
    private static readonly DateTimeOffset Registered = new(2026, 12, 20, 7, 2, 11, TimeSpan.Zero);

    private readonly FakeTelegramLinkGateway links = new();
    private readonly FakeHistoryGateway koha = new();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Rule_2_no_text_lists_every_link_with_its_patron_and_the_time_in_the_librarys_time_zone(string? text)
    {
        links.Found = new ListedPage<TelegramLink>(
            212,
            [
                new TelegramLink(-1001234567890123, 51, false, Registered),
                new TelegramLink(7, 52, true, Registered),
                new TelegramLink(8, 51, true, Registered),
            ]);
        koha.Patrons.Add(new HistoryPerson(51, "415", "Mei Ling", "Tan"));
        koha.Patrons.Add(new HistoryPerson(52, null, null, "Lim"));

        var result = await ExecuteAsync(text, page: 3, pageSize: 25);

        Assert.True(result.IsSuccess);
        Assert.Equal(212, result.Value.Total);
        var local = new DateTimeOffset(2026, 12, 20, 15, 2, 11, TimeSpan.FromHours(8));
        var tan = new TelegramLinkPatronResponse("51", "415", "Mei Ling Tan");
        Assert.Equal(
            [
                new TelegramLinkResponse("-1001234567890123", tan, false, local),
                new TelegramLinkResponse("7", new TelegramLinkPatronResponse("52", null, "Lim"), true, local),
                new TelegramLinkResponse("8", tan, true, local),
            ],
            result.Value.Links);
        Assert.Equal(TimeSpan.FromHours(8), result.Value.Links[0].RegisteredAt.Offset);
        Assert.Equal([((TelegramLinkFilter?)null, 3, 25)], links.Listed);

        // One read of Koha for all the patrons of the page, and none for a card number.
        Assert.Equal(["patrons"], koha.Calls);
        Assert.Equal([51, 52], koha.Asked["patrons"]);
    }

    [Fact]
    public async Task Rule_5_a_link_whose_patron_koha_does_not_hold_is_listed_without_a_patron()
    {
        links.Found = new ListedPage<TelegramLink>(1, [new TelegramLink(7, 99, true, Registered)]);

        var result = await ExecuteAsync(null);

        Assert.True(result.IsSuccess);
        var link = Assert.Single(result.Value.Links);
        Assert.Equal(("7", (TelegramLinkPatronResponse?)null), (link.ChatId, link.Patron));
    }

    [Fact]
    public async Task An_empty_page_asks_koha_for_no_patron()
    {
        var result = await ExecuteAsync(null);

        Assert.True(result.IsSuccess);
        Assert.Equal((0, 0), (result.Value.Total, result.Value.Links.Count));
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("415", 415L)]
    [InlineData("0415", 415L)]
    [InlineData("\t 00415 ", 415L)]
    public async Task Rule_3_a_number_is_compared_with_the_chat_id_and_with_the_card_number_without_leading_zeros(string text, long chatId)
    {
        koha.Patrons.Add(new HistoryPerson(51, "415", "Mei Ling", "Tan"));

        var result = await ExecuteAsync(text);

        Assert.True(result.IsSuccess);
        Assert.Equal("415", koha.AskedCardNumber);
        Assert.Equal(new TelegramLinkFilter(chatId, 51), Assert.Single(links.Listed).Filter);
    }

    [Theory]
    [InlineData("9223372036854775807", 9223372036854775807L)]
    [InlineData("9223372036854775808", null)]
    [InlineData("999999999999999999999999999999", null)]
    public async Task Rule_3_a_number_that_no_patron_has_and_that_fits_no_chat_id_finds_nothing(string text, long? chatId)
    {
        var result = await ExecuteAsync(text);

        Assert.True(result.IsSuccess);
        Assert.Equal(new TelegramLinkFilter(chatId, null), Assert.Single(links.Listed).Filter);
    }

    [Theory]
    [InlineData("-1001234567890123", -1001234567890123L)]
    [InlineData("-415", -415L)]
    [InlineData("000", 0L)]
    public async Task Rule_3_a_negative_number_and_zero_are_no_card_number(string text, long chatId)
    {
        koha.Patrons.Add(new HistoryPerson(51, "415", "Mei Ling", "Tan"));

        var result = await ExecuteAsync(text);

        Assert.True(result.IsSuccess);
        Assert.Equal(new TelegramLinkFilter(chatId, null), Assert.Single(links.Listed).Filter);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("-")]
    [InlineData("--5")]
    [InlineData("5-")]
    [InlineData("+5")]
    [InlineData("4 15")]
    [InlineData("4.15")]
    [InlineData("Tan")]
    [InlineData("\u0664\u0661\u0665")]
    public async Task Rule_2_any_other_text_is_refused_without_a_call(string text) =>
        await AssertRefusedAsync(TelegramLinkErrorDefinitions.InvalidSearch, text, 1, 20);

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task Rule_1_a_page_below_1_and_a_page_size_outside_1_to_100_are_refused_without_a_call(int page, int pageSize) =>
        await AssertRefusedAsync(TelegramLinkErrorDefinitions.InvalidPage, null, page, pageSize);

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public async Task Rule_1_a_page_size_of_1_and_of_100_is_accepted(int pageSize) =>
        Assert.True((await ExecuteAsync(null, 1, pageSize)).IsSuccess);

    [Theory]
    [InlineData(null, null, 20)]
    [InlineData(null, 1, null)]
    [InlineData("1234567890123456789012345678901", 1, 20)]
    public async Task A_missing_page_or_page_size_and_a_text_of_31_characters_are_not_in_the_form_of_the_contract(string? text, int? page, int? pageSize) =>
        await AssertRefusedAsync(RequestErrorDefinitions.InvalidRequest, text, page, pageSize);

    [Fact]
    public async Task A_database_that_is_unavailable_fails_the_search()
    {
        links.Found = null;

        var result = await ExecuteAsync("415");

        Assert.Same(TelegramLinkErrorDefinitions.DatabaseUnavailable, result.Error?.Definition);
    }

    private async Task AssertRefusedAsync(ApplicationErrorDefinition expected, string? text, int? page, int? pageSize)
    {
        var result = await ExecuteAsync(text, page, pageSize);

        Assert.Same(expected, result.Error?.Definition);
        Assert.Empty(links.Listed);
        Assert.Empty(koha.Calls);
    }

    private Task<ApplicationResult<TelegramLinkPageResponse>> ExecuteAsync(string? text, int? page = 1, int? pageSize = 20) =>
        new SearchTelegramLinksUseCase(
            links,
            koha,
            new LibraryCalendar(TimeProvider.System, TimeZoneInfo.FindSystemTimeZoneById("Asia/Kuala_Lumpur")))
            .ExecuteAsync(new SearchTelegramLinksRequest(text, page, pageSize), TestContext.Current.CancellationToken);
}
