namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// The codes of Koha's patron attribute types that Minioasis uses.
/// </summary>
internal static class KohaPatronAttributeTypes
{
    /// <summary>The type that holds the patron's IC. The code is fixed (brief 003, part 4).</summary>
    public const string Ic = "IC";

    /// <summary>
    /// The type that holds the patron type booked at a renewal and the day it starts (brief 029, rule 7, and decision
    /// 3; <c>koha-config.md</c>, section 12). Its value is written by <see cref="KohaNextTypeValue"/>.
    /// </summary>
    public const string NextType = "NEXT_TYPE";

    /// <summary>
    /// The type that marks a terminated patron, with the day and the reason (brief 030, rule 6, and decision 6). It is
    /// not repeatable (test Koha, 2026-12-12). Its value is written by <see cref="KohaTerminatedValue"/>.
    /// </summary>
    public const string Terminated = "TERMINATED";

    /// <summary>
    /// The repeatable type that marks a deferred charge, with the charge number as its value (brief 030, rule 5, and
    /// decision 5).
    /// </summary>
    public const string Deferred = "DEFERRED";
}
