using BOF2.Domain.Enums;
using BOF2.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BOF2.Infrastructure.Services;

public static class WalletQueries
{
    /// <summary>Money the user can still spend: payments received, minus withdrawals and purchases that weren't returned.</summary>
    public static async Task<decimal> WalletBalanceAsync(this AppDbContext db, Guid userId, CancellationToken ct, Guid? ignoreWithdrawal = null)
    {
        var earned = await db.Payments.Where(p => p.RecipientId == userId).SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        var withdrawn = await db.Withdrawals
            .Where(w => w.UserId == userId && w.Status != WithdrawalStatus.Rejected && w.Id != ignoreWithdrawal)
            .SumAsync(w => (decimal?)w.Amount, ct) ?? 0;
        var bought = await db.Purchases.Where(p => p.BuyerId == userId && p.Status != PurchaseStatus.Refunded)
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        return earned - withdrawn - bought;
    }
}
