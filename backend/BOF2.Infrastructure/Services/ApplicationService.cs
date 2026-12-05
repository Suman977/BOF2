using System.Data;
using System.Linq.Expressions;
using BOF2.Application.Applications;
using BOF2.Application.Common;
using BOF2.Domain;
using BOF2.Domain.Entities;
using BOF2.Domain.Enums;
using BOF2.Infrastructure.Persistence;
using BOF2.Infrastructure.Push;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BOF2.Infrastructure.Services;

public class ApplicationService(
    AppDbContext db,
    ICurrentUser currentUser,
    IValidator<ApplyRequest> applyValidator,
    IValidator<UpdateApplicationStatusRequest> statusValidator,
    IValidator<SendMessageRequest> messageValidator,
    IValidator<PayApplicantRequest> payValidator,
    IValidator<ClaimPaymentRequest> claimValidator,
    IValidator<DeclineClaimRequest> declineClaimValidator,
    IFileStorage fileStorage,
    PushQueue pushQueue) : IApplicationService
{
    private const string DefaultClaimMessage = "I would like to claim this opportunity.";
    private const string NoPaymentsMessage = "This type of post has no in-app payment. Agree on payment with the company in the chat.";

    private static readonly Expression<Func<PostApplication, ApplicationDto>> ToDto = a => new ApplicationDto(
        a.Id,
        a.PostId,
        a.Post.Title,
        a.Post.Type,
        a.Post.MaximumPayment,
        a.Kind,
        a.Status,
        a.Message,
        a.CreatedAt,
        a.UpdatedAt,
        new ApplicantDto(
            a.Applicant.Id,
            a.Applicant.FullName,
            a.Applicant.AvatarUrl,
            a.Applicant.IndividualProfile != null ? (Gender?)a.Applicant.IndividualProfile.Gender : null,
            a.Applicant.IndividualProfile != null ? a.Applicant.IndividualProfile.Province : null,
            a.Applicant.IndividualProfile != null ? a.Applicant.IndividualProfile.District : null,
            a.Applicant.IndividualProfile != null ? a.Applicant.IndividualProfile.LocalLevel : null,
            a.Applicant.IndividualProfile != null ? a.Applicant.IndividualProfile.DateOfBirth : null,
            a.Applicant.Email,
            a.Applicant.PhoneNumber,
            a.Applicant.IndividualProfile != null ? a.Applicant.IndividualProfile.AdditionalPhoneNumber : null,
            a.Applicant.IndividualProfile != null ? a.Applicant.IndividualProfile.SocialMediaLink : null,
            a.Applicant.Bio,
            a.Applicant.CreatedAt),
        new AuthorDto(
            a.Post.Author.Id,
            a.Post.Author.FullName,
            a.Post.Author.AccountType,
            a.Post.Author.CompanyProfile != null ? a.Post.Author.CompanyProfile.CompanyName : null,
            a.Post.Author.AvatarUrl),
        a.Messages.Count,
        a.Payments.Sum(p => (decimal?)p.Amount) ?? 0,
        a.ClaimedAmount,
        a.ClaimNote,
        a.ClaimedAt,
        a.ClaimAttachmentUrl,
        a.ClaimAttachmentName,
        a.ClaimDeclineReason,
        a.ClaimApprovedAt,
        a.OrderTotal ?? (a.Purchase != null ? (decimal?)a.Purchase.Amount : null),
        a.Purchase != null ? (PurchaseStatus?)a.Purchase.Status : null,
        a.DeliveredAt,
        a.PayoutMethod,
        a.PayoutAccountName,
        a.PayoutAccountNumber);

    public async Task<ApplicationDto> ApplyAsync(Guid postId, ApplyRequest request, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        await applyValidator.ValidateAndThrowAsync(request, ct);

        var post = await db.Posts.AsNoTracking()
                       .Where(p => p.Id == postId)
                       .Select(p => new { p.AuthorId, p.Title, p.Type, p.MinimumNumber, p.MaximumPayment, p.WitnessContactNumber, Applied = p.Applications.Count() })
                       .FirstOrDefaultAsync(ct)
                   ?? throw new NotFoundException("Post not found.");
        if (post.AuthorId == userId)
            throw new ForbiddenException("You cannot apply to your own post.");

        if (await db.Applications.AnyAsync(a => a.PostId == postId && a.ApplicantId == userId, ct))
            throw AlreadyApplied();

        if (PostTypeRules.ApplicationLimit(post.Type, post.MinimumNumber) is { } limit && post.Applied >= limit)
            throw new FieldErrorsException(new Dictionary<string, string[]>
            {
                ["Message"] = ["This post is full: it already has enough applications."],
            });

        var applicantName = await db.Users.Where(u => u.Id == userId).Select(u => u.FullName).FirstAsync(ct);
        var application = new PostApplication
        {
            PostId = postId,
            ApplicantId = userId,
            Kind = request.Kind,
            Message = string.IsNullOrWhiteSpace(request.Message) ? DefaultClaimMessage : request.Message.Trim(),
        };
        var isOrder = !post.Type.UsesPayments();
        var delivery = decimal.TryParse(post.WitnessContactNumber, out var charge) ? charge : 0;
        var total = post.MaximumPayment + delivery;
        if (isOrder && total > 0)
            application.OrderTotal = total;
        db.Applications.Add(application);
        if (!isOrder)
            db.Notify(post.AuthorId, NotificationType.ApplicationReceived,
                $"{applicantName} applied to \"{post.Title}\"",
                application.Message, Link(application.Id), actorId: userId);
        else
        {
            var payment = request.PayFromWallet ? $"Paid Rs. {total:N0} from wallet"
                : total > 0 ? $"Cash on delivery Rs. {total:N0}" : "Cash on delivery";
            db.Notify(post.AuthorId, NotificationType.OrderPlaced,
                $"New order: {applicantName} wants \"{post.Title}\"",
                $"{payment}. Accept or decline the order. {application.Message}", Link(application.Id), actorId: userId);
        }

        try
        {
            if (!request.PayFromWallet)
                await db.SaveChangesAsync(ct);
            else
            {
                if (post.Type != PostType.Type2)
                    throw WalletError("Only products can be bought with wallet money.");
                if (total <= 0)
                    throw WalletError("This product has no price set. Order with cash on delivery and agree on the price in chat.");
                await SaveWithWalletPaymentAsync(application, post.AuthorId, total, ct);
            }
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw AlreadyApplied(); // double click / parallel request
        }

        return await GetAsync(application.Id, ct);
    }

    /// <summary>Serializable so two purchases, or a purchase and a withdrawal, can't both spend the same money.</summary>
    private async Task SaveWithWalletPaymentAsync(PostApplication application, Guid sellerId, decimal total, CancellationToken ct)
    {
        var pending = db.ChangeTracker.Entries().Where(e => e.State == EntityState.Added).Select(e => e.Entity).ToList();
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

            var balance = await db.WalletBalanceAsync(application.ApplicantId, ct);
            if (total > balance)
                throw WalletError($"Not enough money in your wallet: this costs Rs. {total:N0} and you have Rs. {balance:N0}.");

            foreach (var entity in pending) db.Add(entity);
            db.Purchases.Add(new Purchase { ApplicationId = application.Id, BuyerId = application.ApplicantId, SellerId = sellerId, Amount = total });

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }

    public async Task<ApplicationDto> ApproveClaimAsync(Guid id, CancellationToken ct = default)
    {
        var application = await LoadAsCompanyAsync(id, ct);
        if (application.Status != ApplicationStatus.Accepted || application.ClaimedAmount is null || application.ClaimApprovedAt is not null)
            throw new FieldErrorsException(new Dictionary<string, string[]> { ["Status"] = ["There is no claim waiting for your approval."] });

        var amount = application.ClaimedAmount.Value;
        var now = DateTime.UtcNow;
        // Conditional on the amount, so a claim that changed under our feet is not approved unseen.
        var updated = await db.Applications
            .Where(a => a.Id == id && a.Status == ApplicationStatus.Accepted && a.ClaimedAmount == amount && a.ClaimApprovedAt == null)
            .ExecuteUpdateAsync(u => u.SetProperty(a => a.ClaimApprovedAt, now).SetProperty(a => a.UpdatedAt, now), ct);
        if (updated == 0)
            throw new FieldErrorsException(new Dictionary<string, string[]> { ["Status"] = ["The claim changed. Refresh and check again."] });

        var company = await CompanyNameAsync(application.Post.AuthorId, ct);
        db.Notify(application.ApplicantId, NotificationType.ClaimApproved,
            $"{company} approved your claim of Rs. {amount:N0}", "It is now with the admin to be paid into your wallet.", Link(id),
            actorId: application.Post.AuthorId);
        AddMessage(id, application.Post.AuthorId, $"Your claim of Rs. {amount:N0} is approved. The admin will now pay it into your wallet.");
        var applicant = await db.Users.Where(u => u.Id == application.ApplicantId).Select(u => u.FullName).FirstAsync(ct);
        var adminIds = await db.Users.Where(u => u.AccountType == AccountType.Admin && !u.IsDisabled).Select(u => u.Id).ToListAsync(ct);
        foreach (var adminId in adminIds)
            db.Notify(adminId, NotificationType.PaymentClaimed,
                $"{company} approved a claim of Rs. {amount:N0} by {applicant}", $"Pay to {application.PayoutMethod ?? "(no details)"} · {application.PayoutAccountName} · {application.PayoutAccountNumber}. Check the proof first.", "/admin/claims",
                actorId: application.Post.AuthorId);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<PagedResult<ApplicationDto>> ListAsync(ApplicationQuery query, CancellationToken ct = default)
    {
        var applications = VisibleToMe(currentUser.RequireUserId());

        if (query.PostId is { } postId)
            applications = applications.Where(a => a.PostId == postId);
        if (query.Status is { } status)
            applications = applications.Where(a => a.Status == status);
        if (query.PostType is { } postType)
            applications = applications.Where(a => a.Post.Type == postType);
        if (query.Stage is { } stage)
            applications = stage switch
            {
                ApplicationStage.New => applications.Where(a => a.Status == ApplicationStatus.Pending),
                ApplicationStage.Hired => applications.Where(a => a.Status == ApplicationStatus.Accepted && a.ClaimedAmount == null && a.DeliveredAt == null),
                ApplicationStage.Delivered => applications.Where(a => a.Status == ApplicationStatus.Accepted && a.DeliveredAt != null),
                ApplicationStage.Claimed => applications.Where(a => a.Status == ApplicationStatus.Accepted && a.ClaimedAmount != null && a.ClaimApprovedAt == null),
                ApplicationStage.Approved => applications.Where(a => a.Status == ApplicationStatus.Accepted && a.ClaimedAmount != null && a.ClaimApprovedAt != null),
                ApplicationStage.Paid => applications.Where(a => a.Status == ApplicationStatus.Completed),
                _ => applications.Where(a => a.Status == ApplicationStatus.Rejected),
            };

        var total = await applications.CountAsync(ct);
        var items = await applications
            .OrderByDescending(a => a.CreatedAt)
            .Skip(query.Skip)
            .Take(query.PageSize)
            .Select(ToDto)
            .ToListAsync(ct);

        return new PagedResult<ApplicationDto>(items, query.Page, query.PageSize, total);
    }

    public async Task<ApplicationSummaryDto> SummaryAsync(Guid? postId, CancellationToken ct = default)
    {
        var applications = VisibleToMe(currentUser.RequireUserId());
        if (postId is { } id)
            applications = applications.Where(a => a.PostId == id);

        var counts = await applications
            .GroupBy(a => new { a.Status, Claimed = a.ClaimedAmount != null, Approved = a.ClaimApprovedAt != null, Delivered = a.DeliveredAt != null })
            .Select(g => new { g.Key.Status, g.Key.Claimed, g.Key.Approved, g.Key.Delivered, Count = g.Count() })
            .ToListAsync(ct);

        int Count(ApplicationStatus status, bool? claimed = null, bool? approved = null) =>
            counts.Where(c => c.Status == status && (claimed == null || c.Claimed == claimed) && (approved == null || c.Approved == approved)).Sum(c => c.Count);

        return new ApplicationSummaryDto(
            All: counts.Sum(c => c.Count),
            New: Count(ApplicationStatus.Pending),
            Hired: counts.Where(c => c.Status == ApplicationStatus.Accepted && !c.Claimed && !c.Delivered).Sum(c => c.Count),
            Claimed: Count(ApplicationStatus.Accepted, claimed: true, approved: false),
            Approved: Count(ApplicationStatus.Accepted, claimed: true, approved: true),
            Delivered: counts.Where(c => c.Status == ApplicationStatus.Accepted && c.Delivered).Sum(c => c.Count),
            Paid: Count(ApplicationStatus.Completed),
            Declined: Count(ApplicationStatus.Rejected));
    }

    public async Task<ApplicationDto> GetAsync(Guid id, CancellationToken ct = default) =>
        await VisibleToMe(currentUser.RequireUserId()).Where(a => a.Id == id).Select(ToDto).FirstOrDefaultAsync(ct)
        ?? throw new NotFoundException("Application not found.");

    public async Task<ApplicationDto> UpdateStatusAsync(Guid id, UpdateApplicationStatusRequest request, CancellationToken ct = default)
    {
        await statusValidator.ValidateAndThrowAsync(request, ct);
        var application = await LoadAsCompanyAsync(id, ct);
        var isOrder = !application.Post.Type.UsesPayments();

        string? error = null;
        if (request.Status is not (ApplicationStatus.Accepted or ApplicationStatus.Rejected))
            error = "You can only accept or decline an application.";
        else if (application.Status == ApplicationStatus.Completed)
            error = isOrder ? "This order is already completed." : "This job is already paid and closed.";
        else if (application.ClaimedAmount is not null && request.Status == ApplicationStatus.Rejected)
            error = "The applicant has claimed payment. Approve or decline the claim first.";
        else if (isOrder && application.Status == ApplicationStatus.Rejected && request.Status == ApplicationStatus.Accepted)
            error = "This order was cancelled, so it can't be reopened.";
        else if (application.DeliveredAt is not null)
            error = "This order is already marked delivered.";
        if (error is not null)
            throw StatusError(error);
        if (application.Status == request.Status)
            return await GetAsync(id, ct);

        var from = application.Status;
        var companyId = application.Post.AuthorId;
        var applicantId = application.ApplicantId;
        var title = application.Post.Title;
        var total = application.OrderTotal;
        var company = await CompanyNameAsync(companyId, ct);
        var accepted = request.Status == ApplicationStatus.Accepted;

        await TransitionAsync(id, from, request.Status, async () =>
        {
            var refund = accepted ? null : await RefundAsync(id, ct);
            if (!isOrder && accepted)
            {
                db.Notify(applicantId, NotificationType.ApplicationAccepted, $"You are hired by {company}",
                    $"\"{title}\". When the work is done, claim your payment.", Link(id), actorId: companyId);
                AddMessage(id, companyId, $"You are hired for \"{title}\". When the work is done, tap Claim payment and add a photo as proof with your bank or wallet details.");
            }
            else if (!isOrder)
            {
                var cancelled = from == ApplicationStatus.Accepted;
                db.Notify(applicantId, NotificationType.ApplicationRejected,
                    cancelled ? $"{company} cancelled your hire for \"{title}\"" : $"{company} chose someone else for \"{title}\"",
                    "Keep applying to other advertisements on the feed.", Link(id), actorId: companyId);
                AddMessage(id, companyId, cancelled ? $"The hire for \"{title}\" has been cancelled." : $"Sorry, we chose someone else for \"{title}\" this time.");
            }
            else if (accepted)
            {
                var paid = await db.Purchases.AnyAsync(p => p.ApplicationId == id && p.Status != PurchaseStatus.Refunded, ct);
                var payment = paid ? "It is already paid from your wallet."
                    : total is { } t ? $"Cash on delivery: please keep Rs. {t:N0} ready." : "Cash on delivery: pay when it arrives.";
                db.Notify(applicantId, NotificationType.OrderAccepted, $"{company} accepted your order \"{title}\"", payment, Link(id), actorId: companyId);
                AddMessage(id, companyId, $"Your order for \"{title}\" is accepted. {payment}");
            }
            else
            {
                var money = refund is { } r ? $"Rs. {r:N0} is back in your wallet." : "You were not charged.";
                db.Notify(applicantId, NotificationType.OrderDeclined, $"{company} declined your order \"{title}\"", money, Link(id), actorId: companyId);
                AddMessage(id, companyId, $"Your order for \"{title}\" was declined. {money}");
            }
        }, ct);

        return await GetAsync(id, ct);
    }

    public async Task<ApplicationDto> MarkDeliveredAsync(Guid id, DeliveredRequest request, CancellationToken ct = default)
    {
        var application = await LoadAsCompanyAsync(id, ct);
        if (application.Post.Type.UsesPayments() || application.Status != ApplicationStatus.Accepted || application.DeliveredAt is not null)
            throw StatusError("Only an accepted product order can be marked delivered.");

        var method = request.PayoutMethod?.Trim() ?? "";
        var accountName = request.PayoutAccountName?.Trim() ?? "";
        var accountNumber = request.PayoutAccountNumber?.Trim() ?? "";
        var paidFromWallet = await db.Purchases.AnyAsync(p => p.ApplicationId == id && p.Status == PurchaseStatus.Held, ct);
        if (paidFromWallet && (method.Length is 0 or > 60 || accountName.Length is 0 or > 100 || accountNumber.Length is 0 or > 60))
            throw new FieldErrorsException(new Dictionary<string, string[]>
            {
                ["PayoutMethod"] = ["Add your bank or wallet details so the admin can pay you."],
            });

        var companyId = application.Post.AuthorId;
        var applicantId = application.ApplicantId;
        var title = application.Post.Title;
        var company = await CompanyNameAsync(companyId, ct);

        await TransitionAsync(id, ApplicationStatus.Accepted, ApplicationStatus.Accepted, async () =>
        {
            var now = DateTime.UtcNow;
            await db.Applications.Where(a => a.Id == id).ExecuteUpdateAsync(u => u.SetProperty(a => a.DeliveredAt, now), ct);
            db.Notify(applicantId, NotificationType.OrderDelivered, $"{company} delivered \"{title}\"",
                "Open the order and tap \"I received it\" once you have it.", Link(id), actorId: companyId);
            AddMessage(id, companyId, $"\"{title}\" is marked delivered. Please tap \"I received it\" once you have it.");

            // Wallet orders: the admin holds the money and can pay the seller now.
            var held = await db.Purchases.Where(p => p.ApplicationId == id && p.Status == PurchaseStatus.Held)
                .Select(p => (decimal?)p.Amount).FirstOrDefaultAsync(ct);
            if (held is { } amount)
            {
                await db.Purchases.Where(p => p.ApplicationId == id)
                    .ExecuteUpdateAsync(u => u
                        .SetProperty(p => p.PayoutMethod, method)
                        .SetProperty(p => p.PayoutAccountName, accountName)
                        .SetProperty(p => p.PayoutAccountNumber, accountNumber), ct);
                foreach (var adminId in await AdminIdsAsync(ct))
                    db.Notify(adminId, NotificationType.OrderDelivered, $"\"{title}\" delivered: pay {company} Rs. {amount:N0}",
                        $"Pay to {method} · {accountName} · {accountNumber}. Then mark the seller paid.", "/admin/claims", actorId: companyId);
            }
        }, ct);

        return await GetAsync(id, ct);
    }

    public async Task<ApplicationDto> ConfirmReceivedAsync(Guid id, CancellationToken ct = default)
    {
        var application = await LoadAsApplicantAsync(id, ct);
        if (application.Post.Type.UsesPayments() || application.Status != ApplicationStatus.Accepted || application.DeliveredAt is null)
            throw StatusError("You can confirm once the seller marks the order delivered.");

        var buyerId = application.ApplicantId;
        var sellerId = application.Post.AuthorId;
        var title = application.Post.Title;
        var buyer = await db.Users.Where(u => u.Id == buyerId).Select(u => u.FullName).FirstAsync(ct);
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var moved = await db.Applications
                .Where(a => a.Id == id && a.Status == ApplicationStatus.Accepted && a.DeliveredAt != null)
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.Status, ApplicationStatus.Completed).SetProperty(a => a.UpdatedAt, DateTime.UtcNow), ct);
            if (moved == 0)
                throw StatusError("This order was just changed. Refresh and check again.");
            db.Notify(sellerId, NotificationType.OrderCompleted, $"{buyer} received \"{title}\"", "The order is completed.", Link(id), actorId: buyerId);
            AddMessage(id, buyerId, $"I received \"{title}\". Thank you!");
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });

        return await GetAsync(id, ct);
    }

    public async Task<ApplicationDto> CancelOrderAsync(Guid id, CancellationToken ct = default)
    {
        var application = await LoadAsApplicantAsync(id, ct);
        if (application.Post.Type.UsesPayments() || application.Status != ApplicationStatus.Pending)
            throw StatusError("You can only cancel an order before the seller accepts it.");

        var buyerId = application.ApplicantId;
        var sellerId = application.Post.AuthorId;
        var title = application.Post.Title;
        var buyer = await db.Users.Where(u => u.Id == buyerId).Select(u => u.FullName).FirstAsync(ct);

        await TransitionAsync(id, ApplicationStatus.Pending, ApplicationStatus.Rejected, async () =>
        {
            var refund = await RefundAsync(id, ct);
            db.Notify(sellerId, NotificationType.OrderDeclined, $"{buyer} cancelled the order \"{title}\"",
                "There is nothing to deliver.", Link(id), actorId: buyerId);
            if (refund is { } amount)
                db.Notify(buyerId, NotificationType.PaymentReceived, $"Rs. {amount:N0} is back in your wallet",
                    $"You cancelled \"{title}\".", "/wallet");
            AddMessage(id, buyerId, $"I cancelled my order for \"{title}\".");
        }, ct);

        return await GetAsync(id, ct);
    }

    /// <summary>
    /// Moves an application between statuses only if nobody else moved it first (seller and buyer can act at
    /// the same moment), and saves the side effects in the same transaction.
    /// </summary>
    private async Task TransitionAsync(Guid id, ApplicationStatus from, ApplicationStatus to, Func<Task> effects, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var moved = await db.Applications
                .Where(a => a.Id == id && a.Status == from && a.DeliveredAt == null
                            && (to != ApplicationStatus.Rejected || a.ClaimedAmount == null))
                .ExecuteUpdateAsync(u => u.SetProperty(a => a.Status, to).SetProperty(a => a.UpdatedAt, DateTime.UtcNow), ct);
            if (moved == 0)
                throw StatusError("This was just changed. Refresh and check again.");
            await effects();
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });
    }

    /// <summary>Gives held wallet money back to the buyer. Returns the amount, or null when nothing was held.</summary>
    private async Task<decimal?> RefundAsync(Guid applicationId, CancellationToken ct)
    {
        var order = await db.Purchases.FirstOrDefaultAsync(p => p.ApplicationId == applicationId && p.Status == PurchaseStatus.Held, ct);
        if (order is null)
            return null;
        order.Status = PurchaseStatus.Refunded;
        order.UpdatedAt = DateTime.UtcNow;
        return order.Amount;
    }

    /// <summary>A chat message written for the sender when something happens; saved with the next SaveChanges.</summary>
    private void AddMessage(Guid applicationId, Guid senderId, string content, string? attachmentUrl = null, string? attachmentName = null) =>
        db.ApplicationMessages.Add(new ApplicationMessage
        {
            ApplicationId = applicationId,
            SenderId = senderId,
            Content = content.Length <= 2000 ? content : content[..1999] + "…",
            AttachmentUrl = attachmentUrl,
            AttachmentName = attachmentName,
        });

    private Task<List<Guid>> AdminIdsAsync(CancellationToken ct) =>
        db.Users.Where(u => u.AccountType == AccountType.Admin && !u.IsDisabled).Select(u => u.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<ApplicationMessageDto>> ListMessagesAsync(Guid id, CancellationToken ct = default)
    {
        await EnsureParticipantAsync(id, ct);

        var messages = await db.ApplicationMessages.AsNoTracking()
            .Where(m => m.ApplicationId == id)
            .OrderBy(m => m.CreatedAt)
            .Take(500)
            .ToListAsync(ct);

        var senders = await db.LoadAuthorsAsync(messages.Select(m => m.SenderId), ct);
        return messages.Select(m => new ApplicationMessageDto(m.Id, m.ApplicationId, m.Content, m.CreatedAt, senders[m.SenderId], m.AttachmentUrl, m.AttachmentName)).ToList();
    }

    public async Task<ApplicationMessageDto> SendMessageAsync(Guid id, SendMessageRequest request, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        await messageValidator.ValidateAndThrowAsync(request, ct);
        var (applicantId, companyId, postTitle) = await EnsureParticipantAsync(id, ct);

        var message = new ApplicationMessage { ApplicationId = id, SenderId = userId, Content = request.Content.Trim() };
        db.ApplicationMessages.Add(message);
        await db.SaveChangesAsync(ct);

        // Sending means you've seen the conversation up to here.
        await SetReadAsync(id, userId == applicantId, message.CreatedAt, ct);

        var sender = (await db.LoadAuthorsAsync([userId], ct))[userId];
        // Chat lives in Messages (with its own badge), not in the notification list; the phone still gets a push.
        // One tag per conversation, so a burst of messages shows as one notification.
        pushQueue.Enqueue(new PushNote(userId == applicantId ? companyId : applicantId,
            sender.DisplayName, $"{postTitle}: {message.Content}", ChatLink(id), $"chat-{id}"));

        return new ApplicationMessageDto(message.Id, id, message.Content, message.CreatedAt, sender, null, null);
    }

    public async Task<PagedResult<ChatSummaryDto>> ListChatsAsync(ChatQuery query, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        var chats = MyChats(userId);
        var total = await chats.CountAsync(ct);

        var rows = await chats
            .OrderByDescending(c => c.LastAt)
            .Skip(query.Skip)
            .Take(query.PageSize)
            .Select(c => new
            {
                c.App.Id,
                c.App.PostId,
                c.App.Post.Title,
                c.App.Status,
                c.App.ClaimedAmount,
                c.App.ClaimApprovedAt,
                c.App.DeliveredAt,
                c.App.Post.Type,
                c.App.ApplicantId,
                CompanyId = c.App.Post.AuthorId,
                Last = c.App.Messages.OrderByDescending(m => m.CreatedAt).Select(m => new { m.Content, m.SenderId }).FirstOrDefault(),
                c.App.Message,
                c.LastAt,
                c.Unread,
            })
            .ToListAsync(ct);

        var people = await db.LoadAuthorsAsync(rows.Select(r => r.ApplicantId == userId ? r.CompanyId : r.ApplicantId), ct);
        var items = rows.Select(r => new ChatSummaryDto(
            r.Id, r.PostId, r.Title, r.Status, r.ClaimedAmount, r.ClaimApprovedAt, r.DeliveredAt, r.Type,
            people[r.ApplicantId == userId ? r.CompanyId : r.ApplicantId],
            r.Last?.Content ?? r.Message,
            (r.Last?.SenderId ?? r.ApplicantId) == userId,
            r.LastAt,
            r.Unread)).ToList();

        return new PagedResult<ChatSummaryDto>(items, query.Page, query.PageSize, total);
    }

    public Task<int> UnreadChatCountAsync(CancellationToken ct = default) =>
        MyChats(currentUser.RequireUserId()).CountAsync(c => c.Unread > 0, ct);

    public async Task MarkChatReadAsync(Guid id, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        var (applicantId, _, _) = await EnsureParticipantAsync(id, ct);
        await SetReadAsync(id, userId == applicantId, DateTime.UtcNow, ct);
    }

    public async Task<IReadOnlyList<ApplicationPostDto>> ListPostsAsync(CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        return await db.Posts.AsNoTracking()
            .Where(p => p.AuthorId == userId && p.Applications.Any())
            .OrderByDescending(p => p.Applications.Max(a => a.CreatedAt))
            .Select(p => new ApplicationPostDto(
                p.Id,
                p.Title,
                p.Applications.Count(),
                p.Applications.Count(a => a.Status == ApplicationStatus.Pending),
                p.Applications.Count(a => a.Status == ApplicationStatus.Accepted && a.ClaimedAmount != null)))
            .Take(50)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Conversations the user takes part in (as applicant or as the posting company), with the time of the last
    /// activity and how many messages from the other side arrived after the user last opened the chat.
    /// The application message itself counts as the first message from the applicant.
    /// </summary>
    private IQueryable<ChatRow> MyChats(Guid userId) =>
        db.Applications.AsNoTracking()
            .Where(a => a.ApplicantId == userId || a.Post.AuthorId == userId)
            .Select(a => new { App = a, ReadAt = a.ApplicantId == userId ? a.ApplicantReadAt : a.CompanyReadAt })
            .Select(x => new ChatRow
            {
                App = x.App,
                LastAt = x.App.Messages.Max(m => (DateTime?)m.CreatedAt) ?? x.App.CreatedAt,
                Unread = x.App.Messages.Count(m => m.SenderId != userId && (x.ReadAt == null || m.CreatedAt > x.ReadAt))
                         + (x.App.ApplicantId != userId && x.ReadAt == null ? 1 : 0),
            });

    private sealed class ChatRow
    {
        public PostApplication App { get; init; } = null!;
        public DateTime LastAt { get; init; }
        public int Unread { get; init; }
    }

    private Task SetReadAsync(Guid id, bool asApplicant, DateTime at, CancellationToken ct) =>
        asApplicant
            ? db.Applications.Where(a => a.Id == id).ExecuteUpdateAsync(s => s.SetProperty(a => a.ApplicantReadAt, at), ct)
            : db.Applications.Where(a => a.Id == id).ExecuteUpdateAsync(s => s.SetProperty(a => a.CompanyReadAt, at), ct);

    public async Task<ApplicationDto> ClaimAsync(Guid id, ClaimPaymentRequest request, FileUpload? proof, CancellationToken ct = default)
    {
        var userId = currentUser.RequireUserId();
        await claimValidator.ValidateAndThrowAsync(request, ct);
        if (proof is null)
            throw new FieldErrorsException(new Dictionary<string, string[]> { ["Proof"] = ["Add a photo or file as proof of your work."] });
        ImageRules.EnsureValidImageOrPdf(proof, "Proof");

        var application = await db.Applications.Include(a => a.Post).FirstOrDefaultAsync(a => a.Id == id, ct)
                          ?? throw new NotFoundException("Application not found.");
        if (application.ApplicantId != userId)
            throw new NotFoundException("Application not found.");

        // One open claim per job: only while hired, and only if nothing is claimed or paid yet.
        string? error = null;
        if (!application.Post.Type.UsesPayments())
            error = NoPaymentsMessage;
        else if (application.Status == ApplicationStatus.Completed)
            error = "This job is already paid.";
        else if (application.Status != ApplicationStatus.Accepted)
            error = "You can claim payment once the company hires you.";
        else if (application.ClaimedAmount is not null)
            error = "You have already claimed payment for this job. Wait for the company to pay or decline it.";
        else if (application.Post.MaximumPayment > 0 && request.Amount > application.Post.MaximumPayment)
            error = $"The most this post pays is Rs. {application.Post.MaximumPayment:N0}.";
        if (error is not null)
            throw AmountError(error);

        var amount = decimal.Round(request.Amount, 2);
        var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        var method = request.PayoutMethod.Trim();
        var accountName = request.PayoutAccountName.Trim();
        var accountNumber = request.PayoutAccountNumber.Trim();
        var now = DateTime.UtcNow;
        var proofUrl = proof is null ? null : await fileStorage.SaveAsync(proof, "claims", ct);
        var proofName = proof is null ? null : Path.GetFileName(proof.FileName) is { Length: > 0 } n ? n[..Math.Min(n.Length, 200)] : "proof";

        // Conditional update so a double tap can't claim twice.
        var updated = await db.Applications
            .Where(a => a.Id == id && a.Status == ApplicationStatus.Accepted && a.ClaimedAmount == null)
            .ExecuteUpdateAsync(u => u
                .SetProperty(a => a.ClaimedAmount, amount)
                .SetProperty(a => a.ClaimNote, note)
                .SetProperty(a => a.ClaimedAt, now)
                .SetProperty(a => a.ClaimApprovedAt, (DateTime?)null)
                .SetProperty(a => a.ClaimAttachmentUrl, proofUrl)
                .SetProperty(a => a.ClaimAttachmentName, proofName)
                .SetProperty(a => a.ClaimDeclineReason, (string?)null)
                .SetProperty(a => a.PayoutMethod, method)
                .SetProperty(a => a.PayoutAccountName, accountName)
                .SetProperty(a => a.PayoutAccountNumber, accountNumber)
                .SetProperty(a => a.UpdatedAt, now), ct);
        if (updated == 0)
        {
            await fileStorage.DeleteAsync(proofUrl, ct);
            throw AmountError("You have already claimed payment for this job.");
        }

        var name = await db.Users.Where(u => u.Id == userId).Select(u => u.FullName).FirstAsync(ct);
        // The company checks the proof first; the admin only sees the claim once it is approved.
        db.Notify(application.Post.AuthorId, NotificationType.PaymentClaimed,
            $"{name} claimed Rs. {amount:N0} for \"{application.Post.Title}\"",
            "Check the proof and payment details, then approve or decline the claim.",
            Link(id),
            actorId: userId);
        // The claim, its proof and where to pay also land in the chat.
        AddMessage(id, userId,
            $"Payment claim: Rs. {amount:N0}\n{(note is null ? "" : note + "\n")}Pay to: {method}\nAccount name: {accountName}\nAccount / ID: {accountNumber}",
            proofUrl, proofName);

        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ApplicationDto> DeclineClaimAsync(Guid id, DeclineClaimRequest request, CancellationToken ct = default)
    {
        await declineClaimValidator.ValidateAndThrowAsync(request, ct);
        // The company decides until it approves; after that only the admin can turn the claim down.
        var application = currentUser.IsAdmin ? await LoadAsPayerAsync(id, ct) : await LoadAsCompanyAsync(id, ct);
        if (!currentUser.IsAdmin && application.ClaimApprovedAt is not null)
            throw new FieldErrorsException(new Dictionary<string, string[]> { ["Reason"] = ["You already approved this claim. It is with the admin now."] });
        if (application.Status != ApplicationStatus.Accepted || application.ClaimedAmount is null)
            throw new FieldErrorsException(new Dictionary<string, string[]> { ["Reason"] = ["There is no claim waiting on this job."] });

        var claimed = application.ClaimedAmount.Value;
        application.ClaimedAmount = null;
        application.ClaimNote = null;
        application.ClaimedAt = null;
        application.ClaimApprovedAt = null;
        application.ClaimAttachmentUrl = null;
        application.ClaimAttachmentName = null;
        application.ClaimDeclineReason = request.Reason.Trim();
        application.UpdatedAt = DateTime.UtcNow;

        var decidedBy = currentUser.IsAdmin ? "The admin" : await CompanyNameAsync(application.Post.AuthorId, ct);
        db.Notify(application.ApplicantId, NotificationType.ClaimDeclined,
            $"{decidedBy} declined your claim of Rs. {claimed:N0}",
            $"{application.ClaimDeclineReason} You can fix it and claim again.",
            Link(id),
            actorId: currentUser.RequireUserId());
        // The old proof file is kept: the chat still shows it.
        AddMessage(id, currentUser.RequireUserId(), $"Claim of Rs. {claimed:N0} declined: {application.ClaimDeclineReason}\nPlease fix it and claim again.");

        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ApplicationDto> PayAsync(Guid id, PayApplicantRequest request, CancellationToken ct = default)
    {
        await payValidator.ValidateAndThrowAsync(request, ct);
        var application = await LoadAsPayerAsync(id, ct);

        string? error = null;
        if (!application.Post.Type.UsesPayments())
            error = NoPaymentsMessage;
        else if (application.Status == ApplicationStatus.Completed)
            error = "This job is already paid.";
        else if (application.Status != ApplicationStatus.Accepted)
            error = "Hire the applicant before paying them.";
        else if (application.ClaimedAmount is null)
            error = "Wait for the applicant to claim payment. You'll be notified.";
        else if (application.ClaimApprovedAt is null)
            error = "The company has to approve this claim before it can be paid.";
        if (error is not null)
            throw AmountError(error);

        var amount = application.ClaimedAmount!.Value;
        var companyId = application.Post.AuthorId;

        // Serializable + conditional close so two taps on Pay can never create two payments.
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

            var closed = await db.Applications
                .Where(a => a.Id == id && a.Status == ApplicationStatus.Accepted && a.ClaimedAmount == amount && a.ClaimApprovedAt != null)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(a => a.Status, ApplicationStatus.Completed)
                    .SetProperty(a => a.UpdatedAt, DateTime.UtcNow), ct);
            if (closed == 0)
                throw AmountError("This job was just paid or the claim changed. Refresh and check again.");

            db.Payments.Add(new Payment
            {
                ApplicationId = id,
                PayerId = companyId,
                RecipientId = application.ApplicantId,
                Amount = amount,
                Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim(),
            });

            // The payment stays on the company's job; the admin only settles it.
            var company = await CompanyNameAsync(companyId, ct);
            db.Notify(application.ApplicantId, NotificationType.PaymentReceived,
                $"You were paid Rs. {amount:N0}", $"From {company} for \"{application.Post.Title}\". It's now in your wallet.", "/wallet",
                actorId: currentUser.RequireUserId());
            AddMessage(id, currentUser.RequireUserId(), $"Rs. {amount:N0} has been paid into the wallet for \"{application.Post.Title}\".");

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });

        return await GetAsync(id, ct);
    }

    private IQueryable<PostApplication> VisibleToMe(Guid userId)
    {
        var applications = db.Applications.AsNoTracking();
        return currentUser.IsAdmin
            ? applications
            : applications.Where(a => a.ApplicantId == userId || a.Post.AuthorId == userId);
    }

    /// <summary>Who may pay or decline a claim: admins, and the posting company only when <see cref="PaymentRules.CompanyPaysClaims"/>.</summary>
    private async Task<PostApplication> LoadAsPayerAsync(Guid id, CancellationToken ct)
    {
        if (currentUser.IsAdmin)
            return await db.Applications.Include(a => a.Post).FirstOrDefaultAsync(a => a.Id == id, ct)
                   ?? throw new NotFoundException("Application not found.");
        if (!PaymentRules.CompanyPaysClaims)
            throw new ForbiddenException("Payment claims are paid by the admin.");
        return await LoadAsCompanyAsync(id, ct);
    }

    private async Task<PostApplication> LoadAsCompanyAsync(Guid id, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var application = await db.Applications.Include(a => a.Post).FirstOrDefaultAsync(a => a.Id == id, ct)
                          ?? throw new NotFoundException("Application not found.");
        if (application.Post.AuthorId != userId)
            throw new ForbiddenException("Only the company that posted this can do that.");
        return application;
    }

    private async Task<PostApplication> LoadAsApplicantAsync(Guid id, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        return await db.Applications.Include(a => a.Post).FirstOrDefaultAsync(a => a.Id == id && a.ApplicantId == userId, ct)
               ?? throw new NotFoundException("Order not found.");
    }

    private async Task<(Guid ApplicantId, Guid CompanyId, string PostTitle)> EnsureParticipantAsync(Guid id, CancellationToken ct)
    {
        var userId = currentUser.RequireUserId();
        var info = await db.Applications.AsNoTracking()
                       .Where(a => a.Id == id)
                       .Select(a => new { a.ApplicantId, CompanyId = a.Post.AuthorId, a.Post.Title })
                       .FirstOrDefaultAsync(ct)
                   ?? throw new NotFoundException("Application not found.");
        if (info.ApplicantId != userId && info.CompanyId != userId && !currentUser.IsAdmin)
            throw new NotFoundException("Application not found.");
        return (info.ApplicantId, info.CompanyId, info.Title);
    }

    private Task<string> CompanyNameAsync(Guid userId, CancellationToken ct) =>
        db.Users.Where(u => u.Id == userId)
            .Select(u => u.CompanyProfile != null ? u.CompanyProfile.CompanyName : u.FullName)
            .FirstAsync(ct);

    private static string Link(Guid applicationId) => $"/applications?id={applicationId}";

    private static string ChatLink(Guid applicationId) => $"/messages/{applicationId}";

    private static FieldErrorsException AmountError(string message) =>
        new(new Dictionary<string, string[]> { ["Amount"] = [message] });

    private static FieldErrorsException StatusError(string message) =>
        new(new Dictionary<string, string[]> { ["Status"] = [message] });

    private static FieldErrorsException WalletError(string message) =>
        new(new Dictionary<string, string[]> { ["Wallet"] = [message] });

    private static FieldErrorsException AlreadyApplied() =>
        new(new Dictionary<string, string[]> { ["Message"] = ["You have already applied to this post."] });
}
