using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The check of brief 059, part 3, against the test Koha (TS-013). It runs the use cases of Application with the Koha
/// integration, as Api does, and deletes the title and the copies that it adds. It needs the item type <c>TEST</c>
/// (<c>koha-config.md</c>), and skips itself when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class TitleByBarcodeTestKohaChecks
{
    /// <summary>The one item type of the test Koha (<c>koha-config.md</c>).</summary>
    private const string MaterialType = "TEST";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rules_059_2_and_3_a_whole_barcode_finds_its_title_in_any_letter_case_and_a_part_of_it_finds_nothing()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var unique = TestKohaTitles.UniqueBarcode();
        var name = $"CHECK059 {unique}";
        var titleId = await AddTitleAsync(host, titles, name);
        await AddCopyAsync(host, titleId, $"{unique}1");
        await AddCopyAsync(host, titleId, $"{unique}12");

        var found = await FindAsync(host, $"{unique}1".ToLowerInvariant());
        var part = await FindAsync(host, unique);

        Assert.True(found.IsSuccess, $"Expected the title, got {found.Error?.Definition.Code}.");
        Assert.Equal(new TitleOfCopyResponse(titleId, name), found.Value);
        Assert.False(part.IsSuccess, "A part of a barcode found a title.");
        Assert.Equal("titles.barcode_not_found", part.Error.Definition.Code);
    }

    private static async Task<string> AddTitleAsync(TestKohaHost host, TestKohaTitles titles, string name)
    {
        var result = await host.Resolve<AddTitleUseCase>()
            .ExecuteAsync(new AddTitleRequest { Title = name, MaterialTypeId = MaterialType, NoIsbn = true, NoAuthor = true, LanguageIds = ["chi"] }, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected a title, got {result.Error?.Definition.Code}.");
        titles.Created(result.Value.Id);
        return result.Value.Id;
    }

    private static async Task AddCopyAsync(TestKohaHost host, string titleId, string barcode)
    {
        var result = await host.Resolve<AddCopyUseCase>()
            .ExecuteAsync(new AddCopyRequest(titleId) { Barcode = barcode }, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected a copy, got {result.Error?.Definition.Code}.");
    }

    private static Task<ApplicationResult<TitleOfCopyResponse>> FindAsync(TestKohaHost host, string barcode) =>
        host.Resolve<FindTitleByBarcodeUseCase>()
            .ExecuteAsync(new FindTitleByBarcodeRequest(barcode), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
}
