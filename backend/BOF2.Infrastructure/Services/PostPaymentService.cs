using BOF2.Application.Common;
using BOF2.Application.PostPayments;
using BOF2.Domain;
using BOF2.Domain.Entities;
using BOF2.Domain.Enums;
using BOF2.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BOF2.Infrastructure.Services;

public class PostPaymentService(AppDbContext db, ICurrentUser currentUser, IFileStorage fileStorage) : IPostPaymentService
{
    public async Task<PaymentInfoDto> GetInfoAsync(CancellationToken ct = default) =>
        ToDto(await db.PaymentSettings.AsNoTracking().FirstOrDefaultAsync(ct));

    public async Task<PaymentInfoDto> UpdateInfoAsync(PaymentInfoRequest request, FileUpload? qr, CancellationToken ct = default)
    {
        if (qr is not null) ImageRules.EnsureValid(qr, "Qr");
        var accountName = Clean(request.AccountName, 150, "AccountName");
        var instructions = Clean(request.Instructions, 500, "Instructions");

        var settings = await db.PaymentSettings.FirstOrDefaultAsync(ct);
        if (settings is null)
            db.PaymentSettings.Add(settings = new PaymentSettings());
        if (qr is null && settings.QrImageUrl is null)
            throw FieldError("Qr", "Upload your QR code.");

        var old = settings.QrImageUrl;
        if (qr is not null) settings.QrImageUrl = await fileStorage.SaveAsync(qr, "payment", ct);
        settings.AccountName = accountName;
        settings.Instructions = instructions;
        settings.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);

        if (old != settings.QrImageUrl) await fileStorage.DeleteAsync(old, ct);
        return ToDto(settings);
    }

    public async Task<PagedResult<AdminPostPaymentDto>> ListAsync(PostPaymentQuery query, CancellationToken ct = default)
    {
        if (query.Status == PostPaymentStatus.NotRequired)
            return new PagedResult<AdminPostPaymentDto>([], query.Page, query.PageSize, 0);

        var posts = db.Posts.AsNoTracking().Where(p => p.PaymentStatus == query.Status);
        var total = await posts.CountAsync(ct);
        // The queue is oldest first; the history is newest first.
        var ordered = query.Status == PostPaymentStatus.Pending
            ? posts.OrderBy(p => p.PaymentSubmittedAt)
            : posts.OrderByDescending(p => p.PaymentReviewedAt);
        var items = await ordered.Skip(query.Skip).Take(query.PageSize)
            .Select(p => new AdminPostPaymentDto(
                p.Id, p.Title, p.Requirement, p.MediaUrl,
                p.AuthorId,
                p.Author.CompanyProfile != null ? p.Author.CompanyProfile.CompanyName : p.Author.FullName,
                p.Author.Email!, p.Author.PhoneNumber,
                p.MinimumNumber, p.MaximumPayment,
                p.PaymentAmount - p.FeeAmount, p.FeeAmount, p.PaymentAmount,
                p.PaymentTransactionId!, p.PaymentStatus,
                p.PaymentSubmittedAt ?? p.CreatedAt, p.PaymentReviewedAt, p.PaymentRejectReason, p.Type))
            .ToListAsync(ct);
        return new PagedResult<AdminPostPaymentDto>(items, query.Page, query.PageSize, total);
    }

    public async Task<PlatformWalletDto> GetWalletAsync(CancellationToken ct = default)
    {
        var verified = db.Posts.Where(p => p.PaymentStatus == PostPaymentStatus.Verified);
        var pending = db.Posts.Where(p => p.PaymentStatus == PostPaymentStatus.Pending);

        var fee = await verified.SumAsync(p => (decimal?)p.FeeAmount, ct) ?? 0;
        var received = await verified.SumAsync(p => (decimal?)p.PaymentAmount, ct) ?? 0;
        var paid = await db.Payments.Where(x => x.Application.Post.PaymentStatus == PostPaymentStatus.Verified)
            .SumAsync(x => (decimal?)x.Amount, ct) ?? 0;

        return new PlatformWalletDto(fee, received, paid, received - fee - paid,
            await pending.CountAsync(ct), await pending.SumAsync(p => (decimal?)p.PaymentAmount, ct) ?? 0);
    }

    public async Task VerifyAsync(Guid postId, CancellationToken ct = default)
    {
        var post = await LoadPendingAsync(postId, ct);
        var now = DateTime.UtcNow;
        await ReviewAsync(async () =>
        {
            // Publishing: CreatedAt moves to now, so it arrives at the top of the feed.
            var moved = await db.Posts.Where(p => p.Id == postId && p.PaymentStatus == PostPaymentStatus.Pending)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(p => p.PaymentStatus, PostPaymentStatus.Verified)
                    .SetProperty(p => p.PaymentReviewedAt, now)
                    .SetProperty(p => p.CreatedAt, now), ct);
            if (moved == 0) throw AlreadyReviewed();

            db.Notify(post.AuthorId, NotificationType.PostPublished, $"\"{post.Title}\" is now live",
                $"Your payment of Rs. {post.PaymentAmount:N0} is verified and the post is published in the feed.",
                $"/posts/{postId}", actorId: currentUser.RequireUserId());
        }, ct);
    }

    public async Task RejectAsync(Guid postId, RejectPostPaymentRequest request, CancellationToken ct = default)
    {
        var reason = request.Reason?.Trim() ?? "";
        if (reason.Length is 0 or > 300)
            throw FieldError("Reason", "Say why, in up to 300 characters.");

        var post = await LoadPendingAsync(postId, ct);
        var now = DateTime.UtcNow;
        await ReviewAsync(async () =>
        {
            var moved = await db.Posts.Where(p => p.Id == postId && p.PaymentStatus == PostPaymentStatus.Pending)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(p => p.PaymentStatus, PostPaymentStatus.Rejected)
                    .SetProperty(p => p.PaymentReviewedAt, now)
                    .SetProperty(p => p.PaymentRejectReason, reason), ct);
            if (moved == 0) throw AlreadyReviewed();

            db.Notify(post.AuthorId, NotificationType.PostPaymentRejected, $"Payment for \"{post.Title}\" was not verified",
                $"{reason} Edit the post and send the correct transaction ID.", $"/posts/{postId}/edit",
                actorId: currentUser.RequireUserId());
        }, ct);
    }

    /// <summary>The status change and its notification are saved together or not at all.</summary>
    private async Task ReviewAsync(Func<Task> change, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            await change();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }

    private async Task<Post> LoadPendingAsync(Guid postId, CancellationToken ct)
    {
        var post = await db.Posts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == postId, ct)
                   ?? throw new NotFoundException("Post not found.");
        return post.PaymentStatus == PostPaymentStatus.Pending ? post : throw AlreadyReviewed();
    }

    private static FieldErrorsException AlreadyReviewed() =>
        FieldError("Status", "This payment is no longer waiting for verification.");

    private static FieldErrorsException FieldError(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });

    private static string? Clean(string? value, int max, string field)
    {
        var text = value?.Trim();
        if (text?.Length > max) throw FieldError(field, $"Use up to {max} characters.");
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static PaymentInfoDto ToDto(PaymentSettings? s) =>
        new(s?.QrImageUrl, s?.AccountName, s?.Instructions, PaymentRules.PlatformFeeRate, PaymentRules.ProductListingFee);
}
