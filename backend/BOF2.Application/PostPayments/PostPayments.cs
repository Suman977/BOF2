using BOF2.Application.Common;
using BOF2.Domain.Enums;

namespace BOF2.Application.PostPayments;

/// <summary>What the post form shows so a company can pay.</summary>
public record PaymentInfoDto(string? QrImageUrl, string? AccountName, string? Instructions, decimal FeeRate, decimal ProductFee);

public class PaymentInfoRequest
{
    public string? AccountName { get; set; }
    public string? Instructions { get; set; }
}

public class PostPaymentQuery : PageQuery
{
    public PostPaymentStatus Status { get; set; } = PostPaymentStatus.Pending;
}

/// <summary>One post's prepayment, for the admin to check.</summary>
public record AdminPostPaymentDto(
    Guid PostId,
    string Title,
    string Requirement,
    string? MediaUrl,
    Guid CompanyId,
    string CompanyName,
    string CompanyEmail,
    string? CompanyPhone,
    int Creators,
    decimal PayPerCreator,
    decimal Budget,
    decimal Fee,
    decimal Total,
    string TransactionId,
    PostPaymentStatus Status,
    DateTime SubmittedAt,
    DateTime? ReviewedAt,
    string? RejectReason,
    PostType Type);

/// <summary>Money from verified posts.</summary>
public record PlatformWalletDto(
    decimal FeeEarned,
    decimal TotalReceived,
    decimal PaidToCreators,
    /// <summary>Received for creators and not yet paid out to them.</summary>
    decimal HeldForCreators,
    int PendingCount,
    decimal PendingAmount);

public record RejectPostPaymentRequest(string Reason);

public interface IPostPaymentService
{
    Task<PaymentInfoDto> GetInfoAsync(CancellationToken ct = default);
    Task<PaymentInfoDto> UpdateInfoAsync(PaymentInfoRequest request, FileUpload? qr, CancellationToken ct = default);
    Task<PagedResult<AdminPostPaymentDto>> ListAsync(PostPaymentQuery query, CancellationToken ct = default);
    Task<PlatformWalletDto> GetWalletAsync(CancellationToken ct = default);
    Task VerifyAsync(Guid postId, CancellationToken ct = default);
    Task RejectAsync(Guid postId, RejectPostPaymentRequest request, CancellationToken ct = default);
}
