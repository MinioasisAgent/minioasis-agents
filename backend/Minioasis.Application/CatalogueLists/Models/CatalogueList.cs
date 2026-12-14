namespace Minioasis.Application.CatalogueLists.Models;

/// <summary>
/// One of the lists that staff keep in Minioasis and that the library system holds (brief 026, decision 1; brief 032,
/// decision 2).
/// </summary>
public enum CatalogueList
{
    /// <summary>The publishers that a title may name.</summary>
    Publishers = 1,

    /// <summary>The sources that a copy may name: where the library got it.</summary>
    Sources,

    /// <summary>The series that a title may belong to (brief 032).</summary>
    Series,

    /// <summary>The tags that a title may have (brief 032).</summary>
    Tags,
}
