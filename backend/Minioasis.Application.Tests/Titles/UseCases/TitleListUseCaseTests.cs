using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

/// <summary>
/// <c>listMaterialTypes</c> and <c>listLanguages</c>.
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
        var koha = new FakeTitleKoha { MaterialTypes = Unordered };

        var result = await new ListMaterialTypesUseCase(koha).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            [new("AUD", "Book"), new("BK", "Book"), new("EMPTY", "EMPTY"), new("MAG", "magazine"), new MaterialTypeResponse("NONE", "NONE")],
            result.Value);
    }

    [Fact]
    public async Task Lists_the_languages_by_name_without_regard_to_letter_case_then_by_code()
    {
        var koha = new FakeTitleKoha { Languages = Unordered };

        var result = await new ListLanguagesUseCase(koha).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            [new("AUD", "Book"), new("BK", "Book"), new("EMPTY", "EMPTY"), new("MAG", "magazine"), new LanguageResponse("NONE", "NONE")],
            result.Value);
    }

    [Fact]
    public async Task An_empty_list_is_an_empty_answer()
    {
        var koha = new FakeTitleKoha { MaterialTypes = [] };

        var result = await new ListMaterialTypesUseCase(koha).ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.Empty(result.Value!);
    }
}
