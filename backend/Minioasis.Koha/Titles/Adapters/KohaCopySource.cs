namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// How a copy's source is read from Koha: it is the item's <c>acquisition_source</c> (brief 026, decision 3).
/// </summary>
internal static class KohaCopySource
{
    /// <summary>
    /// The source, or <c>null</c> when the item has none. An empty text is none too, so that staff never see an empty
    /// source as a value.
    /// </summary>
    public static string? Read(string? acquisitionSource) =>
        string.IsNullOrEmpty(acquisitionSource) ? null : acquisitionSource;
}
