using BOF2.Domain.Entities;
using BOF2.Domain.Enums;

namespace BOF2.Infrastructure.Persistence;

public static class PostVisibility
{
    /// <summary>
    /// Posts this user may see: published ones, plus their own that still wait for payment verification.
    /// Admins see everything.
    /// </summary>
    public static IQueryable<Post> VisibleTo(this IQueryable<Post> posts, Guid? userId, bool isAdmin) =>
        isAdmin
            ? posts
            : posts.Where(p => p.PaymentStatus == PostPaymentStatus.NotRequired
                               || p.PaymentStatus == PostPaymentStatus.Verified
                               || p.AuthorId == userId);
}
