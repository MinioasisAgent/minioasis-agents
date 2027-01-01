using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Results;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The patron type <c>DEPCHECK</c> (fee 0, 12 months, deposit 50), which the checks of briefs 030, 051, and 060 share,
/// and the type <c>DEPHIGH</c> (fee 40.00, 12 months, deposit 80), to which the checks of brief 060 upgrade. Koha's
/// REST API cannot delete a category (brief 004, part 4), so each is created once and kept for later runs.
/// </summary>
internal static class TestKohaDepositType
{
    public const string Code = "DEPCHECK";

    public const int Deposit = 50;

    public const string HighCode = "DEPHIGH";

    public const int HighFee = 40;

    public const int HighDeposit = 80;

    /// <summary>The limits that the checks of brief 051 save for the type: a book limit of 3 and the values of <c>SPIKE</c>.</summary>
    public static readonly SetPatronTypeLimitsRequest Limits = new(Code, 3, 21, 2, 14, 0.5m, 5, 3);

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>
    /// Creates the type <c>DEPCHECK</c> with the adapter of <c>addPatronType</c> when the test Koha lacks it, so that
    /// the request is exactly the one that Minioasis sends, and keeps it for later runs.
    /// </summary>
    public static Task EnsureAsync(TestKohaHost host, HttpClient client) =>
        EnsureAsync(host, client, Code, new AddPatronTypeRequest("Deposit check (brief 030)", 3, 0, 12, 21, 2, 14, 0.5m, 5, 3, Deposit));

    /// <summary>
    /// Creates the type <c>DEPHIGH</c> as <see cref="EnsureAsync(TestKohaHost, HttpClient)"/> creates <c>DEPCHECK</c>.
    /// </summary>
    public static Task EnsureHighAsync(TestKohaHost host, HttpClient client) =>
        EnsureAsync(host, client, HighCode, new AddPatronTypeRequest("High deposit check (brief 060)", 3, HighFee, 12, 21, 2, 14, 0.5m, 5, 3, HighDeposit));

    private static async Task EnsureAsync(TestKohaHost host, HttpClient client, string code, AddPatronTypeRequest type)
    {
        using (var existing = await client.GetAsync("patron_categories?_per_page=-1", Cancellation))
        {
            Assert.Equal(HttpStatusCode.OK, existing.StatusCode);
            var categories = await existing.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
            if (categories.EnumerateArray().Any(category => category.GetProperty("patron_category_id").GetString() == code))
            {
                return;
            }
        }

        Assert.True(NewPatronType.TryCreate(
            type,
            out var patronType,
            out _));
        await host.Resolve<IAddPatronCategoryGateway>()
            .AddPatronCategoryAsync(code, patronType, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
    }

    /// <summary>
    /// Saves <see cref="Limits"/> through <c>setPatronTypeLimits</c>, which also sets the fine cap of brief 051, rule 1:
    /// 50 divided by 3, rounded up, 16.67.
    /// </summary>
    public static async Task<ApplicationResult<SetPatronTypeLimitsResponse>> SaveLimitsAsync(TestKohaHost host) =>
        await host.Resolve<SetPatronTypeLimitsUseCase>().ExecuteAsync(Limits, Cancellation).WaitAsync(CheckLimit, Cancellation);
}
