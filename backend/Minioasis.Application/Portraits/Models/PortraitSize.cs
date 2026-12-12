namespace Minioasis.Application.Portraits.Models;

/// <summary>
/// The two images of a portrait (brief 018, part 2, step 2).
/// </summary>
public enum PortraitSize
{
    /// <summary>The image for the patron's page: at most 102,400 bytes.</summary>
    Standard = 1,

    /// <summary>The image for lists: at most 10,240 bytes.</summary>
    Thumbnail,
}
