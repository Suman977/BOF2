using BOF2.Domain.Enums;

namespace BOF2.Domain.Entities;

/// <summary>
/// A product bought with wallet money. The amount leaves the buyer's wallet at once; the admin then pays the seller
/// and marks it settled. If the seller declines the order first, it is refunded to the buyer.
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

    /// <summary>Where the admin pays the seller; given when the order is marked delivered. Only the admin sees it.</summary>
    public string? PayoutMethod { get; set; }
    public string? PayoutAccountName { get; set; }
    public string? PayoutAccountNumber { get; set; }
    public PurchaseStatus Status { get; set; } = PurchaseStatus.Held;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
