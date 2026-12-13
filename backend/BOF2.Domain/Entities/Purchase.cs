using BOF2.Domain.Enums;

namespace BOF2.Domain.Entities;

/// <summary>
/// A product bought with wallet money. The amount leaves the buyer's wallet at once and reaches the seller's
/// wallet after delivery (see WalletQueries.ReleasedSales). If the order is declined first, it is refunded.
/// </summary>
public class Purchase
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ApplicationId { get; set; }
    public PostApplication Application { get; set; } = null!;

    public Guid BuyerId { get; set; }
    public AppUser Buyer { get; set; } = null!;

    public Guid SellerId { get; set; }
    public AppUser Seller { get; set; } = null!;

    public decimal Amount { get; set; }

    public PurchaseStatus Status { get; set; } = PurchaseStatus.Held;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
