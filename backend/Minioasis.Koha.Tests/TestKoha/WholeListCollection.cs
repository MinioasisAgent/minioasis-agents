using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The test Koha checks that compare Koha's count of a whole list, such as every patron or every returned loan, with
/// the pages that Minioasis reads. Another check that adds a patron or returns a book at the same time would change
/// the list between two reads, so the checks of this collection run alone.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class WholeListCollection
{
    public const string Name = "Test Koha checks that read a whole list";
}
