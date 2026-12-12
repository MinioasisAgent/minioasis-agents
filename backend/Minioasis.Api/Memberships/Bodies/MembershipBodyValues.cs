using Minioasis.Application.Memberships.Models;

namespace Minioasis.Api.Memberships.Bodies;

/// <summary>
/// The JSON values of the enumerations of brief 029 in <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal static class MembershipBodyValues
{
    public static string Payment(MembershipPayment payment) => payment switch
    {
        MembershipPayment.None => "none",
        MembershipPayment.Recorded => "recorded",
        MembershipPayment.NotConfirmed => "not_confirmed",
        _ => throw new ArgumentOutOfRangeException(nameof(payment), payment, "No such state of payment."),
    };
}
