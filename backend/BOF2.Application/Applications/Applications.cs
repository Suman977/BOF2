using BOF2.Application.Common;
using BOF2.Domain.Enums;
using FluentValidation;

namespace BOF2.Application.Applications;

/// <summary>PayFromWallet: product orders only; takes price + delivery charge from the buyer's wallet.</summary>
public record ApplyRequest(ApplicationKind Kind, string? Message, bool PayFromWallet = false);

public record UpdateApplicationStatusRequest(ApplicationStatus Status);

public record SendMessageRequest(string Content);

/// <summary>The company pays exactly the claimed amount. The note is shown in the applicant's wallet.</summary>
public record PayApplicantRequest(string? Note);

public record DeclineClaimRequest(string Reason);

/// <summary>The seller's bank or wallet; required only when the buyer paid from their wallet, so the admin can pay the seller.</summary>
public record DeliveredRequest(string? PayoutMethod, string? PayoutAccountName, string? PayoutAccountNumber);

/// <summary>An accepted applicant asks the company to pay them. Bound from multipart/form-data; the proof file is passed separately.</summary>
public class ClaimPaymentRequest
{
    public decimal Amount { get; set; }
    public string? Note { get; set; }

    /// <summary>The bank or mobile wallet to be paid into.</summary>
    public string PayoutMethod { get; set; } = string.Empty;
    public string PayoutAccountName { get; set; } = string.Empty;
    public string PayoutAccountNumber { get; set; } = string.Empty;
}

public record ApplicantDto(
    Guid Id,
    string FullName,
    string? AvatarUrl,
    Gender? Gender,
    string? Province,
    string? District,
    string? LocalLevel,
    DateOnly? DateOfBirth,
    string? Email,
    string? PhoneNumber,
    string? AdditionalPhoneNumber,
    string? SocialMediaLink,
    string? Bio,
    DateTime JoinedAt);

public record ApplicationDto(
    Guid Id,
    Guid PostId,
    string PostTitle,
    PostType PostType,
    decimal PostMaximumPayment,
    ApplicationKind Kind,
    ApplicationStatus Status,
    string Message,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    ApplicantDto Applicant,
    AuthorDto Company,
    int MessageCount,
    decimal PaidAmount,
    decimal? ClaimedAmount,
    string? ClaimNote,
    DateTime? ClaimedAt,
    string? ClaimAttachmentUrl,
    string? ClaimAttachmentName,
    string? ClaimDeclineReason,
    DateTime? ClaimApprovedAt,
    /// <summary>Product orders: price + delivery charge.</summary>
    decimal? OrderAmount,
    /// <summary>Product orders paid from the wallet; null means cash on delivery.</summary>
    PurchaseStatus? OrderStatus,
    DateTime? DeliveredAt,
    string? PayoutMethod,
    string? PayoutAccountName,
    string? PayoutAccountNumber);

public record ApplicationMessageDto(Guid Id, Guid ApplicationId, string Content, DateTime CreatedAt, AuthorDto Sender, string? AttachmentUrl, string? AttachmentName);

/// <summary>
/// One row in the Messages list. Every application is a conversation: it starts with the application message,
/// and <see cref="Other"/> is the person on the other side (the applicant for companies, the company for individuals).
/// </summary>
public record ChatSummaryDto(
    Guid ApplicationId,
    Guid PostId,
    string PostTitle,
    ApplicationStatus Status,
    decimal? ClaimedAmount,
    DateTime? ClaimApprovedAt,
    DateTime? DeliveredAt,
    PostType PostType,
    AuthorDto Other,
    string LastMessage,
    bool LastFromMe,
    DateTime LastAt,
    int Unread);

public class ChatQuery : PageQuery;

public record ApplicationPostDto(Guid PostId, string Title, int Total, int New, int ToPay);

/// <summary>Where a job really is. "Hired" splits into Hired (working) and Claimed (waiting to be paid).</summary>
public enum ApplicationStage
{
    New = 1,
    Hired = 2,
    Claimed = 3,
    Paid = 4,
    Declined = 5,
    /// <summary>Claim approved by the company, waiting for the admin to pay.</summary>
    Approved = 6,
    /// <summary>Product order marked delivered, waiting for the buyer to confirm.</summary>
    Delivered = 7
}

public class ApplicationQuery : PageQuery
{
    public Guid? PostId { get; set; }
    public ApplicationStatus? Status { get; set; }
    public ApplicationStage? Stage { get; set; }
    public PostType? PostType { get; set; }
}

public record ApplicationSummaryDto(int All, int New, int Hired, int Claimed, int Approved, int Delivered, int Paid, int Declined);

public class ApplyValidator : AbstractValidator<ApplyRequest>
{
    public ApplyValidator()
    {
        RuleFor(x => x.Kind).IsInEnum();
        RuleFor(x => x.Message).NotEmpty().WithMessage("Write a short message for the company.")
            .When(x => x.Kind == ApplicationKind.Apply);
        RuleFor(x => x.Message).MaximumLength(1500);
    }
}

public class UpdateApplicationStatusValidator : AbstractValidator<UpdateApplicationStatusRequest>
{
    public UpdateApplicationStatusValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
    }
}

public class SendMessageValidator : AbstractValidator<SendMessageRequest>
{
    public SendMessageValidator()
    {
        RuleFor(x => x.Content).NotEmpty().MaximumLength(2000);
    }
}

public class PayApplicantValidator : AbstractValidator<PayApplicantRequest>
{
    public PayApplicantValidator()
    {
        RuleFor(x => x.Note).MaximumLength(200);
    }
}

public class DeclineClaimValidator : AbstractValidator<DeclineClaimRequest>
{
    public DeclineClaimValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Tell them why, so they can fix the claim.").MaximumLength(300);
    }
}

public class ClaimPaymentValidator : AbstractValidator<ClaimPaymentRequest>
{
    public ClaimPaymentValidator()
    {
        RuleFor(x => x.Amount).GreaterThan(0).LessThan(10_000_000);
        RuleFor(x => x.Note).MaximumLength(200);
        RuleFor(x => x.PayoutMethod).NotEmpty().WithMessage("Choose your bank or wallet.").MaximumLength(60);
        RuleFor(x => x.PayoutAccountName).NotEmpty().WithMessage("Enter the account holder's name.").MaximumLength(100);
        RuleFor(x => x.PayoutAccountNumber).NotEmpty().WithMessage("Enter your account number or wallet ID.").MaximumLength(60);
    }
}

public interface IApplicationService
{
    Task<ApplicationDto> ApplyAsync(Guid postId, ApplyRequest request, CancellationToken ct = default);

    /// <summary>Company: applications on their posts. Individual: their own applications.</summary>
    Task<PagedResult<ApplicationDto>> ListAsync(ApplicationQuery query, CancellationToken ct = default);

    Task<ApplicationDto> GetAsync(Guid id, CancellationToken ct = default);

    Task<ApplicationSummaryDto> SummaryAsync(Guid? postId, CancellationToken ct = default);
    Task<ApplicationDto> UpdateStatusAsync(Guid id, UpdateApplicationStatusRequest request, CancellationToken ct = default);

    /// <summary>Seller marks an accepted product order as delivered.</summary>
    Task<ApplicationDto> MarkDeliveredAsync(Guid id, DeliveredRequest request, CancellationToken ct = default);

    /// <summary>Buyer confirms a delivered product arrived; the order is completed.</summary>
    Task<ApplicationDto> ConfirmReceivedAsync(Guid id, CancellationToken ct = default);

    /// <summary>Buyer cancels an order the seller has not accepted yet; wallet money comes back.</summary>
    Task<ApplicationDto> CancelOrderAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ApplicationMessageDto>> ListMessagesAsync(Guid id, CancellationToken ct = default);

    Task<PagedResult<ChatSummaryDto>> ListChatsAsync(ChatQuery query, CancellationToken ct = default);

    Task<int> UnreadChatCountAsync(CancellationToken ct = default);

    Task MarkChatReadAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<ApplicationPostDto>> ListPostsAsync(CancellationToken ct = default);
    Task<ApplicationMessageDto> SendMessageAsync(Guid id, SendMessageRequest request, CancellationToken ct = default);

    Task<ApplicationDto> ClaimAsync(Guid id, ClaimPaymentRequest request, FileUpload? proof, CancellationToken ct = default);

    /// <summary>Company approves the claim, which sends it to the admin to be paid.</summary>
    Task<ApplicationDto> ApproveClaimAsync(Guid id, CancellationToken ct = default);

    /// <summary>Company (before approving) or admin turns down the claim with a reason; the applicant can claim again.</summary>
    Task<ApplicationDto> DeclineClaimAsync(Guid id, DeclineClaimRequest request, CancellationToken ct = default);

    /// <summary>Company pays the claimed amount; it lands in the applicant's wallet and the job closes.</summary>
    Task<ApplicationDto> PayAsync(Guid id, PayApplicantRequest request, CancellationToken ct = default);
}
