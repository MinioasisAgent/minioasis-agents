namespace Minioasis.Application.Shared.Images;

/// <summary>
/// The two images of a photo: a cover photo (brief 012, part 2, step 3) or a portrait (brief 018, part 2, step 2).
/// The byte limit of each size depends on the kind of photo: <c>CoverImage</c> and <c>PortraitImage</c> state it.
/// </summary>
public enum ImageSize
{
    /// <summary>The image for the record's own page.</summary>
    Standard = 1,

    /// <summary>The image for lists.</summary>
    Thumbnail,
}
