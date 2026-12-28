namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// The codes of Koha's patron attribute types that Minioasis uses.
/// </summary>
internal static class KohaPatronAttributeTypes
{
    /// <summary>
    /// The type that holds the patron's ID (brief 054, part 3). It is unique and not repeatable (<c>koha-config.md</c>).
    /// It replaced the type <c>IC</c> of brief 003, part 4, which Minioasis no longer reads, and which an edit sends back
    /// unchanged (brief 054, rule 3).
    /// </summary>
    public const string IdNumber = "IDNUMBER";

    /// <summary>
    /// The type that holds the patron type booked at a renewal and the day it starts (brief 029, rule 7, and decision
    /// 3; <c>koha-config.md</c>). Its value is written by <see cref="KohaNextTypeValue"/>.
    /// </summary>
    public const string NextType = "NEXT_TYPE";

    /// <summary>
    /// The type that marks a terminated patron, with the day and the reason (brief 030, rule 6, and decision 6). It is
    /// not repeatable (test Koha, 2026-12-12). Its value is written by <see cref="KohaTerminatedValue"/>.
    /// </summary>
    public const string Terminated = "TERMINATED";

    /// <summary>
    /// The type that holds the patron type that the patron last paid for and the fee paid (brief 029, rule 11, and
    /// decision 8). Its value is written by <see cref="KohaTermFeeValue"/>.
    /// </summary>
    public const string TermFee = "TERM_FEE";
}
