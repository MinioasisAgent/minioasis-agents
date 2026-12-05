namespace Minioasis.Koha.Shared.Options;

/// <summary>
/// The connection to Koha, read from the four MINIOASIS_KOHA_* settings (EX-005, brief 003).
/// </summary>
internal sealed class KohaOptions
{
    public const string BaseUrlSetting = "MINIOASIS_KOHA_BASE_URL";
    public const string ClientIdSetting = "MINIOASIS_KOHA_CLIENT_ID";
    public const string ClientSecretSetting = "MINIOASIS_KOHA_CLIENT_SECRET";
    public const string LibraryIdSetting = "MINIOASIS_KOHA_LIBRARY_ID";

    /// <summary>
    /// The one deadline on all Koha work for one request, and on one shared token request (EX-011). Only
    /// <see cref="Handlers.KohaDeadlineHandler"/> applies it.
    /// </summary>
    public static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

    public string? BaseUrl
    {
        get; set;
    }

    public string? ClientId
    {
        get; set;
    }

    public string? ClientSecret
    {
        get; set;
    }

    /// <summary>The code of the library in Koha that every new member belongs to (brief 003, part 3).</summary>
    public string? LibraryId
    {
        get; set;
    }

    /// <summary>
    /// The address of Koha's REST API: the base URL with <c>/api/v1/</c> added. Valid only after validation.
    /// </summary>
    public Uri ApiBaseAddress => new(new Uri(BaseUrl!, UriKind.Absolute), "/api/v1/");
}
