using BOF2.Domain;
using BOF2.Domain.Entities;
using BOF2.Domain.Enums;
using BOF2.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BOF2.Infrastructure.Services;

public static class WalletQueries
{
    /// <summary>
    /// Money the user can still spend or withdraw: payments received and released product sales, minus
    /// withdrawals and purchases that weren't returned.
    /// </summary>
    public static async Task<decimal> WalletBalanceAsync(this AppDbContext db, Guid userId, CancellationToken ct, Guid? ignoreWithdrawal = null)
    {
        var earned = await db.Payments.Where(p => p.RecipientId == userId).SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        var sold = await db.ReleasedSales(userId).SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        var withdrawn = await db.Withdrawals
            .Where(w => w.UserId == userId && w.Status != WithdrawalStatus.Rejected && w.Id != ignoreWithdrawal)
            .SumAsync(w => (decimal?)w.Amount, ct) ?? 0;
        var bought = await db.Purchases.Where(p => p.BuyerId == userId && p.Status != PurchaseStatus.Refunded)
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        return earned + sold - withdrawn - bought;
    }

    /// <summary>
    /// Wallet orders whose money now belongs in the seller's wallet: the buyer confirmed receipt, or the
    /// waiting days after delivery have passed. (Settled ones were already sent to the seller directly.)
    /// </summary>
    public static IQueryable<Purchase> ReleasedSales(this AppDbContext db, Guid sellerId)
    {
        var cutoff = PayoutCutoff();
        return db.Purchases.Where(p => p.SellerId == sellerId && p.Status == PurchaseStatus.Held
                                       && (p.Application.Status == ApplicationStatus.Completed || p.Application.DeliveredAt <= cutoff));
    }

    public static DateTime PayoutCutoff() => DateTime.UtcNow.AddDays(-PaymentRules.SellerPayoutWaitDays);
}
