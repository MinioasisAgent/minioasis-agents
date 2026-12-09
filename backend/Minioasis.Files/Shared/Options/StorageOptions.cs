namespace Minioasis.Files.Shared.Options;

/// <summary>
/// The connection to Minioasis's own file storage, read from the three MINIOASIS_STORAGE_* settings (brief 012,
/// "Configuration").
/// </summary>
internal sealed class StorageOptions
{
    public const string UrlSetting = "MINIOASIS_STORAGE_URL";
    public const string AccessKeyIdSetting = "MINIOASIS_STORAGE_ACCESS_KEY_ID";
    public const string SecretAccessKeySetting = "MINIOASIS_STORAGE_SECRET_ACCESS_KEY";

    /// <summary>The region that the storage is configured with (brief 012, "Configuration").</summary>
    public const string Region = "local";

    /// <summary>The deadline on each storage call (brief 012, part 3).</summary>
    public static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

    /// <summary>The address of the storage's S3 endpoint, such as <c>http://127.0.0.1:5100/s3</c>.</summary>
    public string? Url
    {
        get; set;
    }

    public string? AccessKeyId
    {
        get; set;
    }

    public string? SecretAccessKey
    {
        get; set;
    }
}
