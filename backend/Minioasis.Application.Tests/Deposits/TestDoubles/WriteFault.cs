namespace Minioasis.Application.Tests.Deposits.TestDoubles;

/// <summary>How one write to <see cref="InMemoryKoha"/> fails. In every case, the caller sees that Koha is unavailable.</summary>
public enum WriteFault
{
    /// <summary>Koha records nothing.</summary>
    Refused = 1,

    /// <summary>Koha records the write completely, but its answer is lost.</summary>
    AnswerLost,

    /// <summary>
    /// Koha stores a credit, but its second step, which sets the credit against the charges, fails (brief 060, part 5).
    /// </summary>
    CreditNotApplied,
}
