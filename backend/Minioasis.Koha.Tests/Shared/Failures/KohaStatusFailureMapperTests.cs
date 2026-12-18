using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Koha.Tests.Shared.Failures;

/// <summary>
/// The one translation of a status that an adapter does not use (brief 001, part 3; brief 003, part 3), which every
/// adapter shares through <see cref="KohaFailures.Status"/>.
/// </summary>
public sealed class KohaStatusFailureMapperTests
{
    public static TheoryData<int, string> Statuses => new()
    {
        { 401, "koha.authentication_failed" },
        { 403, "koha.authentication_failed" },
        { 429, "koha.unavailable" },
        { 500, "koha.unavailable" },
        { 502, "koha.unavailable" },
        { 503, "koha.unavailable" },
        { 504, "koha.unavailable" },
        { 599, "koha.unavailable" },
        { 100, "koha.invalid_response" },
        { 200, "koha.invalid_response" },
        { 204, "koha.invalid_response" },
        { 300, "koha.invalid_response" },
        { 301, "koha.invalid_response" },
        { 302, "koha.invalid_response" },
        { 308, "koha.invalid_response" },
        { 400, "koha.invalid_response" },
        { 404, "koha.invalid_response" },
        { 409, "koha.invalid_response" },
        { 418, "koha.invalid_response" },
        { 422, "koha.invalid_response" },
        { 499, "koha.invalid_response" },
        { 600, "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(Statuses))]
    public void Translates_each_status_into_its_failure(int status, string code)
    {
        Assert.Equal(code, KohaStatusFailureMapper.ToFailure(status).Code);
    }

    [Fact]
    public void A_failure_by_status_names_the_operation_the_status_and_the_koha_error_code_and_logs_one_warning()
    {
        var logs = new CapturingLoggerProvider();
        var logger = logs.CreateLogger("test");

        var failure = KohaFailures.Status(logger, "getItem", 503, "under_maintenance");

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.Equal("Koha getItem answered with status 503 and error_code under_maintenance.", failure.Message);
        Assert.Null(failure.InnerException);
        var entry = Assert.Single(logs.Entries);
        Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Warning, entry.Level);
        Assert.Equal("koha.unavailable", entry.Values["ErrorCode"]);
        Assert.Equal(failure.Message, entry.Values["Reason"]);
    }

    [Fact]
    public void An_answer_that_cannot_be_used_is_an_invalid_response_whatever_its_status()
    {
        var logs = new CapturingLoggerProvider();

        var failure = KohaFailures.InvalidAnswer(logs.CreateLogger("test"), "getItem", 200);

        Assert.Same(KohaErrorDefinitions.InvalidResponse, failure.Failure);
        Assert.Equal("Koha getItem answered with status 200, but the answer cannot be used.", failure.Message);
        Assert.Equal("koha.invalid_response", Assert.Single(logs.Entries).Values["ErrorCode"]);
    }
}
