using Xunit;

namespace Minioasis.Files.Tests.Shared.TestDoubles;

/// <summary>
/// The tests that use the one throwaway storage run one at a time, because some of them delete the bucket
/// <c>catalogue</c> or <c>patrons</c> that the others write to.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class StorageCollection
{
    public const string Name = "Throwaway storage";
}
