namespace Minioasis.Api.Loans.Settings;

/// <summary>
/// The multiple of a lost book's price, read from the setting <c>MINIOASIS_LOST_BOOK_PRICE_MULTIPLE</c> (brief 039,
/// rule 6).
/// </summary>
internal sealed class LostBookPriceMultipleOptions
{
    public const string MultipleSetting = "MINIOASIS_LOST_BOOK_PRICE_MULTIPLE";

    /// <summary>The setting's text, such as <c>2</c>.</summary>
    public string? Multiple
    {
        get; set;
    }
}
