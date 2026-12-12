namespace Minioasis.Application.CatalogueLists.Models;

/// <summary>
/// One of the two lists that staff keep in Minioasis and that the library system holds (brief 026, decision 1).
/// </summary>
public enum CatalogueList
{
    /// <summary>The publishers that a title may name.</summary>
    Publishers = 1,

    /// <summary>The sources that a copy may name: where the library got it.</summary>
    Sources,
}
