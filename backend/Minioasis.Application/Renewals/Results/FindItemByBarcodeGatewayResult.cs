using Minioasis.Application.Items.Models;
using Minioasis.Application.Renewals.Outcomes;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Renewals.Results;

/// <summary>
/// The gateway's answer to a search by barcode: the item's number when it was found, otherwise the outcome.
/// </summary>
public sealed class FindItemByBarcodeGatewayResult
{
    private FindItemByBarcodeGatewayResult(FindItemByBarcodeOutcome outcome, ItemId? itemId)
    {
        Outcome = outcome;
        ItemId = itemId;
    }

    public FindItemByBarcodeOutcome Outcome
    {
        get;
    }

    public ItemId? ItemId
    {
        get;
    }

    [MemberNotNullWhen(true, nameof(ItemId))]
    public bool IsFound => Outcome == FindItemByBarcodeOutcome.Found;

    public static FindItemByBarcodeGatewayResult Found(ItemId itemId)
    {
        ArgumentNullException.ThrowIfNull(itemId);
        return new FindItemByBarcodeGatewayResult(FindItemByBarcodeOutcome.Found, itemId);
    }

    public static FindItemByBarcodeGatewayResult Failed(FindItemByBarcodeOutcome outcome)
    {
        if (outcome == FindItemByBarcodeOutcome.Found || !Enum.IsDefined(outcome))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A failure needs a failure outcome.");
        }

        return new FindItemByBarcodeGatewayResult(outcome, null);
    }
}
