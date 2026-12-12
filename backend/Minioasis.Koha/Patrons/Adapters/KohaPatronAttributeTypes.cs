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
}
