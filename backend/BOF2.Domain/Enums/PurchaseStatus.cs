namespace BOF2.Domain.Enums;

public enum PurchaseStatus
{
    /// <summary>Taken from the buyer's wallet; the seller has not been paid yet.</summary>
    Held = 1,

    /// <summary>The admin paid the seller.</summary>
    Settled = 2,

    /// <summary>Returned to the buyer's wallet.</summary>
    Refunded = 3
}
