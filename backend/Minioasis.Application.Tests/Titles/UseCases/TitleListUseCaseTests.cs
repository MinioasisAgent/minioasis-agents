using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

/// <summary>
/// <c>listMaterialTypes</c>, <c>listLanguages</c>, and <c>listRecentTitles</c>.
/// </summary>
public sealed class TitleListUseCaseTests
{
    private static readonly IReadOnlyList<CatalogueValue> Unordered =
    [
        new("MAG", "magazine"),
        new("BK", "Book"),
        new("NONE", null),
        new("EMPTY", ""),
        new("AUD", "Book"),
    ];

    [Fact]
    public async Task Lists_the_material_types_by_name_without_regard_to_letter_case_then_by_code()
    {
        var koha = new FakeTitleKoha { MaterialTypes = ListGatewayResult<CatalogueValue>.Listed(Unordered) };

        var result = await new ListMaterialTypesUseCase(koha).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            [new("AUD", "Book"), new("BK", "Book"), new("EMPTY", "EMPTY"), new("MAG", "magazine"), new MaterialTypeResponse("NONE", "NONE")],
            result.Value);
    }

    [Fact]
    public async Task Lists_the_languages_by_name_without_regard_to_letter_case_then_by_code()
    {
        var koha = new FakeTitleKoha { Languages = ListGatewayResult<CatalogueValue>.Listed(Unordered) };

        var result = await new ListLanguagesUseCase(koha).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            [new("AUD", "Book"), new("BK", "Book"), new("EMPTY", "EMPTY"), new("MAG", "magazine"), new LanguageResponse("NONE", "NONE")],
            result.Value);
    }

    [Fact]
    public async Task An_empty_list_is_an_empty_answer()
    {
        var koha = new FakeTitleKoha { MaterialTypes = ListGatewayResult<CatalogueValue>.Listed([]) };

        var result = await new ListMaterialTypesUseCase(koha).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Empty(result.Value!);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task Each_failure_of_a_list_gives_its_koha_error_and_operation(ListOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha
        {
            MaterialTypes = ListGatewayResult<CatalogueValue>.Failed(outcome),
            Languages = ListGatewayResult<CatalogueValue>.Failed(outcome),
            RecentTitles = ListGatewayResult<RecentTitle>.Failed(outcome),
        };
        var cancellation = TestContext.Current.CancellationToken;

        var materialTypes = await new ListMaterialTypesUseCase(koha).ExecuteAsync(cancellation);
        var languages = await new ListLanguagesUseCase(koha).ExecuteAsync(cancellation);
        var recent = await new ListRecentTitlesUseCase(koha).ExecuteAsync(cancellation);

        Assert.Equal(
            ((code, "titles.list_material_types"), (code, "titles.list_languages"), (code, "titles.list_recent")),
            ((materialTypes.Error?.Definition.Code, materialTypes.Error?.Operation),
             (languages.Error?.Definition.Code, languages.Error?.Operation),
             (recent.Error?.Definition.Code, recent.Error?.Operation)));
    }

    [Fact]
    public async Task Lists_the_10_titles_with_the_highest_numbers_newest_first()
    {
        var koha = new FakeTitleKoha
        {
            RecentTitles = ListGatewayResult<RecentTitle>.Listed(
            [
                .. Enumerable.Range(1, 11).Select(id => new RecentTitle(FakeTitleKoha.Title(id), $"T{id}", null, null)),
                new RecentTitle(FakeTitleKoha.Title(40), "光之書", "羅智成", "9789570812345"),
            ]),
        };

        var result = await new ListRecentTitlesUseCase(koha).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(10, koha.RequestedCount);
        Assert.Equal(["40", "11", "10", "9", "8", "7", "6", "5", "4", "3"], result.Value!.Select(title => title.Id));
        Assert.Equal(new RecentTitleResponse("40", "光之書", "羅智成", "9789570812345"), result.Value![0]);
        Assert.Equal(new RecentTitleResponse("11", "T11", null, null), result.Value![1]);
    }
}
