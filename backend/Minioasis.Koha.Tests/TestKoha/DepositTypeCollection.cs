using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The test Koha checks that save the rules of the patron type <c>DEPCHECK</c> (<see cref="TestKohaDepositType"/>). Two
/// writes of the same rules at the same moment can store a rule twice (<c>limitation.md</c>), so the checks of
/// this collection run one after another.
/// </summary>
[CollectionDefinition(Name)]
public sealed class DepositTypeCollection
{
    public const string Name = "Test Koha checks that save the rules of DEPCHECK";
}
