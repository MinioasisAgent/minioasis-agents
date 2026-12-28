using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The test Koha checks that change Koha's default circulation rule (all libraries, all patron categories, all item
/// types). That rule applies to every patron type, so another check that renews a loan at the same time would be
/// affected. The checks of this collection therefore run alone.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DefaultRuleCollection
{
    public const string Name = "Test Koha checks that change the default circulation rule";
}
