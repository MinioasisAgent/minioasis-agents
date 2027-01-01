using Minioasis.Application.History.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.TelegramLinks.Errors;
using Minioasis.Application.TelegramLinks.Requests;
using Minioasis.Application.TelegramLinks.Responses;
using Minioasis.Application.TelegramLinks.Results;
using Minioasis.Application.TelegramLinks.UseCases;
using Minioasis.Application.Tests.History.TestDoubles;
using Minioasis.Application.Tests.TelegramLinks.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.TelegramLinks.UseCases;

public sealed class DeleteTelegramLinkUseCaseTests
{
    private readonly FakeTelegramLinkGateway links = new();
    private readonly FakeHistoryGateway koha = new();

    [Theory]
    [InlineData("123456789", 123456789L)]
    [InlineData("-1001234567890123", -1001234567890123L)]
    [InlineData("9223372036854775807", long.MaxValue)]
    [InlineData("-9223372036854775808", long.MinValue)]
    public async Task Rule_6_removes_the_link_of_the_chat_and_returns_its_patron_and_card_number(string text, long chatId)
    {
        links.Removal = RemoveTelegramLinkGatewayResult.Removed(51);
        koha.Patrons.Add(new HistoryPerson(51, "415", "Mei Ling", "Tan"));

        var result = await ExecuteAsync(text);

        Assert.Equal(new TelegramLinkDeletedResponse(chatId, 51, "415"), result.Value);
        Assert.Equal([chatId], links.Removed);
    }

    [Fact]
    public async Task Rule_7_the_removal_succeeds_without_a_card_number_when_koha_fails()
    {
        links.Removal = RemoveTelegramLinkGatewayResult.Removed(51);
        koha.PatronFailure = new KohaFailedException(KohaErrorDefinitions.Unavailable, "Koha is away.");

        var result = await ExecuteAsync("7");

        Assert.Equal(new TelegramLinkDeletedResponse(7, 51, null), result.Value);
    }

    [Fact]
    public async Task Rule_5_the_link_of_a_patron_that_koha_does_not_hold_is_removed()
    {
        links.Removal = RemoveTelegramLinkGatewayResult.Removed(99);

        var result = await ExecuteAsync("7");

        Assert.Equal(new TelegramLinkDeletedResponse(7, 99, null), result.Value);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("1.5")]
    [InlineData("-")]
    [InlineData("9223372036854775808")]
    public async Task A_chat_id_that_is_not_a_64_bit_whole_number_is_refused_without_a_call(string text)
    {
        var result = await ExecuteAsync(text);

        Assert.Same(TelegramLinkErrorDefinitions.InvalidIdentifier, result.Error?.Definition);
        Assert.Empty(links.Removed);
    }

    [Fact]
    public async Task A_chat_without_a_link_is_not_found_and_koha_is_not_called()
    {
        var result = await ExecuteAsync("7");

        Assert.Same(TelegramLinkErrorDefinitions.NotFound, result.Error?.Definition);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task A_database_that_is_unavailable_fails_the_removal()
    {
        links.Removal = RemoveTelegramLinkGatewayResult.Unavailable;

        var result = await ExecuteAsync("7");

        Assert.Same(TelegramLinkErrorDefinitions.DatabaseUnavailable, result.Error?.Definition);
        Assert.Empty(koha.Calls);
    }

    private Task<ApplicationResult<TelegramLinkDeletedResponse>> ExecuteAsync(string chatId) =>
        new DeleteTelegramLinkUseCase(links, koha)
            .ExecuteAsync(new DeleteTelegramLinkRequest(chatId), TestContext.Current.CancellationToken);
}
