namespace Minioasis.Application.Tests.Loans.TestDoubles;

/// <summary>A clock that always reads the time the test sets.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
}
