namespace Minioasis.Application.Covers.Models;

/// <summary>
/// The two images of a cover photo (brief 012, part 2, step 3).
/// </summary>
public enum CoverSize
{
    /// <summary>The image for the title's page: at most 204,800 bytes.</summary>
    Standard = 1,

    /// <summary>The image for lists: at most 20,480 bytes.</summary>
    Thumbnail,
}
