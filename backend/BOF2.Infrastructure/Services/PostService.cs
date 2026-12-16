using BOF2.Application.Common;
using BOF2.Application.Posts;
using BOF2.Domain;
using BOF2.Domain.Entities;
using BOF2.Domain.Enums;
using BOF2.Infrastructure.Persistence;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace BOF2.Infrastructure.Services;

public class PostService(
    AppDbContext db,
    ICurrentUser currentUser,
    IFileStorage fileStorage,
    IValidator<PostFormRequest> validator) : IPostService
{
    private const string MediaFolder = "posts";

    public async Task<PagedResult<PostDto>> GetFeedAsync(PostQuery query, CancellationToken ct = default)
    {
        // Posts waiting for payment verification show only to their company and admins.
        var posts = ApplyFilters(db.Posts.AsNoTracking().VisibleTo(currentUser.UserId, currentUser.IsAdmin), query);

        // Full Type 1 posts leave the feed; their company and admins still see them (marked closed).
        if (!currentUser.IsAdmin)
        {
            var viewerId = currentUser.UserId;
            const int perPerson = PostTypeRules.ApplicationsPerPersonNeeded;
            posts = posts.Where(p => p.Type != PostType.Type1
                                     || p.AuthorId == viewerId
                                     || p.Applications.Count() < p.MinimumNumber * perPerson);
        }

        var total = await posts.CountAsync(ct);
        var page = await posts
            .OrderByDescending(p => p.CreatedAt)
            .Skip(query.Skip)
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<PostDto>(await ToDtosAsync(page, ct), query.Page, query.PageSize, total);
    }

    public async Task<PostDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var post = await db.Posts.AsNoTracking().VisibleTo(currentUser.UserId, currentUser.IsAdmin)
                       .FirstOrDefaultAsync(p => p.Id == id, ct)
                   ?? throw new NotFoundException("Post not found.");
        return (await ToDtosAsync([post], ct))[0];
    }

    /// <summary>The most photos a post can have.</summary>
    private const int MaxProductPhotos = 6;

    private static List<string> AllMedia(Post post)
    {
        var list = new List<string>();
        if (!string.IsNullOrEmpty(post.MediaUrl)) list.Add(post.MediaUrl);
        if (!string.IsNullOrEmpty(post.ExtraMediaUrls))
            list.AddRange(post.ExtraMediaUrls.Split('|', StringSplitOptions.RemoveEmptyEntries));
        return list;
    }

    private static void SetMedia(Post post, IReadOnlyList<string> urls)
    {
        post.MediaUrl = urls.Count > 0 ? urls[0] : null;
        post.ExtraMediaUrls = urls.Count > 1 ? string.Join('|', urls.Skip(1)) : null;
    }

    private static void EnsurePhotoCount(PostType type, int count)
    {
        if (count > MaxProductPhotos)
            throw new FieldErrorsException(new Dictionary<string, string[]>
            {
                ["Media"] = [$"You can add up to {MaxProductPhotos} photos."],
            });
    }

    private async Task<List<string>> SaveAllAsync(IReadOnlyList<FileUpload> files, CancellationToken ct)
    {
        var saved = new List<string>();
        try
        {
            foreach (var file in files)
                saved.Add(await fileStorage.SaveAsync(file, MediaFolder, ct));
            return saved;
        }
        catch
        {
            foreach (var url in saved) await fileStorage.DeleteAsync(url, CancellationToken.None);
            throw;
        }
    }

    public async Task<PostDto> CreateAsync(PostFormRequest request, IReadOnlyList<FileUpload> newMedia, FileUpload? video, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        await validator.ValidateAndThrowAsync(request, ct);
        foreach (var file in newMedia) ImageRules.EnsureValid(file, "Media");
        EnsurePhotoCount(request.Type, newMedia.Count);
        if (video is not null) ImageRules.EnsureValidVideo(video, "Video");

        var post = new Post { AuthorId = userId };
        Apply(post, request);
        await SubmitPaymentAsync(post, request.TransactionId, ct);

        var saved = await SaveAllAsync(newMedia, ct);
        SetMedia(post, saved);
        try
        {
            if (video is not null) post.VideoUrl = await fileStorage.SaveVideoAsync(video, MediaFolder, ct);
            db.Posts.Add(post);
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            foreach (var url in saved) await fileStorage.DeleteAsync(url, CancellationToken.None);
            await fileStorage.DeleteAsync(post.VideoUrl, CancellationToken.None);
            throw;
        }

        return await GetByIdAsync(post.Id, ct);
    }

    public async Task<PostDto> UpdateAsync(Guid id, PostFormRequest request, IReadOnlyList<FileUpload> newMedia, FileUpload? video, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == id, ct)
                   ?? throw new NotFoundException("Post not found.");
        if (post.AuthorId != userId)
            throw new ForbiddenException("Only the author can edit this post.");

        await validator.ValidateAndThrowAsync(request, ct);
        foreach (var file in newMedia) ImageRules.EnsureValid(file, "Media");

        var current = AllMedia(post);
        // Absent KeepMedia means the photos were not touched.
        var keep = request.KeepMedia is null
            ? current
            : request.KeepMedia.Where(u => !string.IsNullOrWhiteSpace(u) && current.Contains(u)).Distinct().ToList();
        EnsurePhotoCount(request.Type, keep.Count + newMedia.Count);

        // Otherwise a free product post could be turned into an advertisement that was never paid for.
        if (request.Type != post.Type)
            throw FieldError("Type", "The post type can't be changed. Create a new post instead.");
        // Once money is sent for a number of creators and a price, those two stay as paid. A product's price
        // doesn't change its flat fee, so it stays editable.
        if (post.Type == PostType.Type1 && post.PaymentStatus is PostPaymentStatus.Pending or PostPaymentStatus.Verified
            && (request.MinimumNumber != post.MinimumNumber || request.MaximumPayment != post.MaximumPayment))
            throw FieldError("MaximumPayment", "The number of creators and pay per creator can't change after you paid.");

        Apply(post, request);
        post.UpdatedAt = DateTime.UtcNow;
        if (post.PaymentStatus == PostPaymentStatus.Rejected)
            await SubmitPaymentAsync(post, request.TransactionId, ct);

        if (video is not null) ImageRules.EnsureValidVideo(video, "Video");

        var saved = await SaveAllAsync(newMedia, ct);
        var combined = keep.Concat(saved).ToList();
        SetMedia(post, combined);

        var oldVideo = post.VideoUrl;
        string? newVideo = null;
        try
        {
            if (video is not null) post.VideoUrl = newVideo = await fileStorage.SaveVideoAsync(video, MediaFolder, ct);
            else if (request.RemoveVideo) post.VideoUrl = null;
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            foreach (var url in saved) await fileStorage.DeleteAsync(url, CancellationToken.None);
            await fileStorage.DeleteAsync(newVideo, CancellationToken.None);
            throw;
        }

        if (oldVideo != post.VideoUrl)
            await fileStorage.DeleteAsync(oldVideo, ct);

        foreach (var old in current.Where(u => !combined.Contains(u)))
            await fileStorage.DeleteAsync(old, ct);

        return await GetByIdAsync(post.Id, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == id, ct)
                   ?? throw new NotFoundException("Post not found.");

        if (post.AuthorId != userId && !currentUser.IsAdmin)
            throw new ForbiddenException();

        if (!currentUser.IsAdmin && post.PaymentStatus is PostPaymentStatus.Pending or PostPaymentStatus.Verified)
            throw new ForbiddenException("You have paid for this post, so it can't be deleted. Contact the admin.");

        if (await db.Payments.AnyAsync(p => p.Application.PostId == id, ct))
            throw new ForbiddenException("This post has payments recorded against it, so it can't be deleted.");
        if (await db.Purchases.AnyAsync(p => p.Application.PostId == id && p.Status != PurchaseStatus.Refunded, ct))
            throw new ForbiddenException("This product has paid orders, so it can't be deleted. Decline the open orders first.");

        db.Posts.Remove(post);
        await db.SaveChangesAsync(ct);
        foreach (var url in AllMedia(post))
            await fileStorage.DeleteAsync(url, ct);
        await fileStorage.DeleteAsync(post.VideoUrl, ct);
    }

    private static FieldErrorsException FieldError(string field, string message) =>
        new(new Dictionary<string, string[]> { [field] = [message] });

    /// <summary>
    /// Records the company's payment for a post and asks the admins to check it. The post stays
    /// unpublished until one of them does. The changes are saved together with the post.
    /// </summary>
    private async Task SubmitPaymentAsync(Post post, string? transactionId, CancellationToken ct)
    {
        var id = transactionId?.Trim() ?? "";
        if (id.Length < 4)
            throw FieldError("TransactionId", "Pay using the QR code, then enter the transaction ID.");
        if (!await db.PaymentSettings.AnyAsync(s => s.QrImageUrl != null, ct))
            throw FieldError("TransactionId", "Payments aren't set up yet. Please contact the admin.");

        var lower = id.ToLowerInvariant();
        if (await db.Posts.AnyAsync(p => p.Id != post.Id && p.PaymentTransactionId!.ToLower() == lower
                                         && (p.PaymentStatus == PostPaymentStatus.Pending || p.PaymentStatus == PostPaymentStatus.Verified), ct))
            throw FieldError("TransactionId", "This transaction ID was already used for another post.");

        // An advertisement prepays its creators plus a percentage; a product pays only the flat listing fee.
        var isProduct = post.Type == PostType.Type2;
        var budget = isProduct ? 0 : post.MinimumNumber * post.MaximumPayment;
        post.FeeAmount = isProduct ? PaymentRules.ProductListingFee : PaymentRules.PlatformFee(budget);
        post.PaymentAmount = budget + post.FeeAmount;
        post.PaymentTransactionId = id;
        post.PaymentStatus = PostPaymentStatus.Pending;
        post.PaymentSubmittedAt = DateTime.UtcNow;
        post.PaymentReviewedAt = null;
        post.PaymentRejectReason = null;

        var company = await db.Users.Where(u => u.Id == post.AuthorId)
            .Select(u => u.CompanyProfile != null ? u.CompanyProfile.CompanyName : u.FullName)
            .FirstAsync(ct);
        var adminIds = await db.Users.Where(u => u.AccountType == AccountType.Admin && !u.IsDisabled).Select(u => u.Id).ToListAsync(ct);
        foreach (var adminId in adminIds)
            db.Notify(adminId, NotificationType.PostPaymentSubmitted,
                $"{company} paid Rs. {post.PaymentAmount:N0} for \"{post.Title}\"",
                $"Transaction ID {id}. Check the money arrived, then publish the post.", "/admin/post-payments",
                actorId: post.AuthorId);
    }

    private static void Apply(Post post, PostFormRequest request)
    {
        post.Type = request.Type;
        post.Option = request.Type == PostType.Type1 ? request.Option : null;
        post.Title = request.Title.Trim();
        // Type 2 posts don't ask for gender or number of people: store "both" and 1.
        var isType2 = request.Type == PostType.Type2;
        post.GenderPreference = (isType2 || request.AcceptsMale ? GenderPreference.Male : GenderPreference.None)
                                | (isType2 || request.AcceptsFemale ? GenderPreference.Female : GenderPreference.None);
        post.MinimumNumber = isType2 ? 1 : request.MinimumNumber;
        post.MaximumPayment = request.MaximumPayment;
        post.ContactNumber = request.ContactNumber.Trim();
        post.WitnessContactNumber = request.WitnessContactNumber.Trim();
        post.SocialMediaIds = isType2 || string.IsNullOrWhiteSpace(request.SocialMediaIds) ? null : request.SocialMediaIds.Trim();
        post.IsFromAnywhere = request.IsFromAnywhere;
        post.Province = request.IsFromAnywhere ? null : request.Province;
        post.District = request.IsFromAnywhere || string.IsNullOrWhiteSpace(request.District) ? null : request.District;
        post.LocalLevel = post.District is null || string.IsNullOrWhiteSpace(request.LocalLevel) ? null : request.LocalLevel;
        post.Requirement = request.Requirement.Trim();
    }

    private static IQueryable<Post> ApplyFilters(IQueryable<Post> posts, PostQuery query)
    {
        if (query.AuthorId is { } authorId)
            posts = posts.Where(p => p.AuthorId == authorId);

        if (query.Type is { } type)
            posts = posts.Where(p => p.Type == type);

        // A location filter matches posts for that exact place, posts for the wider area around it
        // (whole district / whole province) and posts open to "anywhere".
        var province = query.Province;
        if (string.IsNullOrWhiteSpace(province) && !string.IsNullOrWhiteSpace(query.District))
            province = BOF2.Domain.NepalLocations.Provinces.FirstOrDefault(p => p.Value.Contains(query.District)).Key;

        if (!string.IsNullOrWhiteSpace(query.LocalLevel) && !string.IsNullOrWhiteSpace(query.District))
            posts = posts.Where(p => p.IsFromAnywhere
                || p.LocalLevel == query.LocalLevel
                || (p.District == query.District && p.LocalLevel == null)
                || (p.Province == province && p.District == null));
        else if (!string.IsNullOrWhiteSpace(query.District))
            posts = posts.Where(p => p.IsFromAnywhere
                || p.District == query.District
                || (p.Province == province && p.District == null));
        else if (!string.IsNullOrWhiteSpace(province))
            posts = posts.Where(p => p.IsFromAnywhere || p.Province == province);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = Projections.ToLikePattern(query.Search);
            posts = posts.Where(p =>
                EF.Functions.ILike(p.Title, pattern) ||
                EF.Functions.ILike(p.Requirement, pattern) ||
                EF.Functions.ILike(p.Author.FullName, pattern) ||
                (p.Author.CompanyProfile != null && EF.Functions.ILike(p.Author.CompanyProfile.CompanyName, pattern)));
        }

        return posts;
    }

    private async Task<List<PostDto>> ToDtosAsync(IReadOnlyList<Post> posts, CancellationToken ct)
    {
        if (posts.Count == 0) return [];

        var ids = posts.Select(p => p.Id).ToList();
        var authors = await db.LoadAuthorsAsync(posts.Select(p => p.AuthorId), ct);

        var reactionCounts = (await db.Reactions.AsNoTracking()
                .Where(r => ids.Contains(r.PostId))
                .GroupBy(r => new { r.PostId, r.Type })
                .Select(g => new { g.Key.PostId, g.Key.Type, Count = g.Count() })
                .ToListAsync(ct))
            .ToLookup(x => x.PostId);

        var feedbackCounts = await db.Feedbacks.AsNoTracking()
            .Where(f => ids.Contains(f.PostId))
            .GroupBy(f => f.PostId)
            .Select(g => new { PostId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PostId, x => x.Count, ct);

        var applicationCounts = await db.Applications.AsNoTracking()
            .Where(a => ids.Contains(a.PostId))
            .GroupBy(a => a.PostId)
            .Select(g => new { PostId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PostId, x => x.Count, ct);

        var mine = currentUser.UserId is { } userId
            ? await db.Reactions.AsNoTracking()
                .Where(r => ids.Contains(r.PostId) && r.UserId == userId)
                .ToDictionaryAsync(r => r.PostId, r => r.Type, ct)
            : [];

        var myApplications = currentUser.UserId is { } applicantId
            ? await db.Applications.AsNoTracking()
                .Where(a => ids.Contains(a.PostId) && a.ApplicantId == applicantId)
                .Select(a => new
                {
                    a.PostId,
                    Summary = new MyApplicationDto(a.Id, a.Status, a.ClaimedAmount, a.Payments.Sum(x => (decimal?)x.Amount) ?? 0, a.ClaimDeclineReason, a.ClaimApprovedAt, a.DeliveredAt),
                })
                .ToDictionaryAsync(a => a.PostId, a => a.Summary, ct)
            : [];

        var viewerId = currentUser.UserId;
        var isAdmin = currentUser.IsAdmin;

        return posts.Select(p => new PostDto(
            p.Id, p.Type, p.Option, p.Title, p.MediaUrl,
            string.IsNullOrEmpty(p.ExtraMediaUrls) ? [] : p.ExtraMediaUrls.Split('|', StringSplitOptions.RemoveEmptyEntries),
            p.VideoUrl,
            p.GenderPreference.HasFlag(GenderPreference.Male),
            p.GenderPreference.HasFlag(GenderPreference.Female),
            p.MinimumNumber, p.MaximumPayment, p.ContactNumber, p.WitnessContactNumber, p.SocialMediaIds, p.IsFromAnywhere, p.Province, p.District, p.LocalLevel,
            p.Requirement, p.CreatedAt, p.UpdatedAt,
            authors[p.AuthorId],
            reactionCounts[p.Id].ToDictionary(c => c.Type, c => c.Count),
            mine.TryGetValue(p.Id, out var my) ? my : null,
            feedbackCounts.GetValueOrDefault(p.Id),
            applicationCounts.GetValueOrDefault(p.Id),
            PostTypeRules.ApplicationLimit(p.Type, p.MinimumNumber),
            PostTypeRules.ApplicationLimit(p.Type, p.MinimumNumber) is { } limit && applicationCounts.GetValueOrDefault(p.Id) >= limit,
            myApplications.GetValueOrDefault(p.Id),
            p.PaymentStatus != PostPaymentStatus.NotRequired && (isAdmin || p.AuthorId == viewerId)
                ? new PostPaymentDto(p.PaymentStatus, p.PaymentAmount - p.FeeAmount, p.FeeAmount, p.PaymentAmount,
                    p.PaymentTransactionId, p.PaymentSubmittedAt, p.PaymentReviewedAt, p.PaymentRejectReason)
                : null)).ToList();
    }
}
