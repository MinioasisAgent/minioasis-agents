using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.Results;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

public sealed class GetTitleUseCaseTests
{
    private static readonly StoredTitle Stored = new()
    {
        Title = "光之書",
        MaterialTypeId = "BK",
        Isbn = "9789570812345",
        ClassMark = "851.486",
        Author = "羅智成",
        Publisher = "聯經",
        Subject = "現代詩",
        LanguageId = "chi",
        Binding = "paperback",
    };

    [Fact]
    public async Task Returns_every_field_with_the_names_of_the_material_type_and_the_language()
    {
        var koha = new FakeTitleKoha { GetTitleResult = GetTitleGatewayResult.Found(Stored, [new StoredCopy(17, "B000123", "851.486 8563:2", "誠品書店")]) };

        var title = await FoundAsync(koha, "42");

        Assert.Equal(42, koha.RequestedTitleId!.Value);
        Assert.Equal(
            ("42", "光之書", new MaterialTypeResponse("BK", "Book"), "9789570812345", "851.486", "羅智成", "聯經", "現代詩", new LanguageResponse("chi", "Chinese"), "paperback"),
            (title.Id, title.Title, title.MaterialType, title.Isbn, title.ClassMark, title.Author, title.Publisher, title.Subject, title.Language, title.Binding));
        Assert.Equal([new CopyResponse("17", "B000123", "851.486 8563:2", "誠品書店")], title.Copies);
        Assert.Equal(["getTitle", "listMaterialTypes", "listLanguages"], koha.Calls);
    }

    [Fact]
    public async Task Rule_013_8_returns_the_copies_in_the_order_of_their_number_oldest_first()
    {
        var koha = new FakeTitleKoha
        {
            GetTitleResult = GetTitleGatewayResult.Found(Stored, [new StoredCopy(30, "C", null, null), new StoredCopy(4, "A", null, null), new StoredCopy(17, null, "S", null)]),
        };

        var title = await FoundAsync(koha, "42");

        Assert.Equal(["4", "17", "30"], title.Copies.Select(copy => copy.Id));
        Assert.Equal(new CopyResponse("17", null, "S", null), title.Copies[1]);
    }

    [Fact]
    public async Task Rule_013_8_a_field_that_the_record_does_not_hold_is_null()
    {
        var koha = new FakeTitleKoha { GetTitleResult = GetTitleGatewayResult.Found(new StoredTitle(), []) };

        var title = await FoundAsync(koha, "42");

        Assert.Equal(
            new TitleResponse { Id = "42", Copies = title.Copies },
            title);
        Assert.Empty(title.Copies);
    }

    [Fact]
    public async Task A_code_that_the_list_does_not_hold_or_that_has_no_description_has_the_code_as_its_name()
    {
        var koha = new FakeTitleKoha
        {
            GetTitleResult = GetTitleGatewayResult.Found(Stored with { MaterialTypeId = "OLD", LanguageId = "eng" }, []),
            Languages = ListGatewayResult<CatalogueValue>.Listed([new("eng", ""), new("ENG", "English")]),
        };

        var title = await FoundAsync(koha, "42");

        Assert.Equal(new MaterialTypeResponse("OLD", "OLD"), title.MaterialType);
        Assert.Equal(new LanguageResponse("eng", "eng"), title.Language);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("042")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    [InlineData(" 42")]
    public async Task Rule_013_1_an_invalid_number_is_refused_without_calling_koha(string id)
    {
        var koha = new FakeTitleKoha();

        var result = await GetAsync(koha, id);

        Assert.Equal("titles.invalid_identifier", result.Error?.Definition.Code);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task A_title_that_koha_does_not_have_is_not_found_with_its_number()
    {
        var koha = new FakeTitleKoha { GetTitleResult = GetTitleGatewayResult.Failed(GetTitleOutcome.NotFound) };

        var result = await GetAsync(koha, "42");

        Assert.Equal("titles.not_found", result.Error?.Definition.Code);
        Assert.Equal(new Dictionary<string, string> { ["id"] = "42" }, result.Error?.Metadata);
        Assert.Equal(["getTitle"], koha.Calls);
    }

    [Theory]
    [InlineData(GetTitleOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(GetTitleOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(GetTitleOutcome.Unavailable, "koha.unavailable")]
    public async Task Each_failure_to_read_the_title_gives_its_koha_error(GetTitleOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { GetTitleResult = GetTitleGatewayResult.Failed(outcome) };

        var result = await GetAsync(koha, "42");

        Assert.Equal(code, result.Error?.Definition.Code);
        Assert.Equal("titles.get", result.Error?.Operation);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failure_to_read_either_list_gives_its_koha_error(ListOutcome outcome, string code)
    {
        var materialTypesDown = new FakeTitleKoha { MaterialTypes = ListGatewayResult<CatalogueValue>.Failed(outcome) };
        var languagesDown = new FakeTitleKoha { Languages = ListGatewayResult<CatalogueValue>.Failed(outcome) };

        var first = await GetAsync(materialTypesDown, "42");
        var second = await GetAsync(languagesDown, "42");

        Assert.Equal((code, code), (first.Error?.Definition.Code, second.Error?.Definition.Code));
    }

    private static Task<ApplicationResult<TitleResponse>> GetAsync(FakeTitleKoha koha, string id) =>
        new GetTitleUseCase(koha, koha, koha).ExecuteAsync(new GetTitleRequest(id), TestContext.Current.CancellationToken);

    private static async Task<TitleResponse> FoundAsync(FakeTitleKoha koha, string id)
    {
        var result = await GetAsync(koha, id);
        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        return result.Value;
    }
}
