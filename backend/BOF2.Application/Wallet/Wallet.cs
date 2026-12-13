using BOF2.Application.Common;
using BOF2.Domain.Enums;
using FluentValidation;

namespace BOF2.Application.Wallet;

public record PaymentDto(Guid Id, decimal Amount, string? Note, DateTime CreatedAt, AuthorDto Payer, Guid PostId, string PostTitle);

public record WithdrawalDto(
    Guid Id,
    decimal Amount,
    string BankName,
    string AccountName,
    string AccountNumber,
    WithdrawalStatus Status,
    string? AdminNote,
    DateTime CreatedAt,
    DateTime? ProcessedAt,
    AuthorDto User);

public record WalletDto(
    decimal Balance,
    decimal TotalEarned,
    decimal PendingWithdrawal,
    decimal TotalWithdrawn,
    IReadOnlyList<PaymentDto> RecentPayments,
    IReadOnlyList<WithdrawalDto> Withdrawals,
    decimal TotalSpent,
    IReadOnlyList<PurchaseDto> Purchases);

public record PurchaseDto(
    Guid Id,
    decimal Amount,
    PurchaseStatus Status,
    DateTime CreatedAt,
    AuthorDto Buyer,
    AuthorDto Seller,
    Guid PostId,
    string PostTitle,
    string Message, DateTime? DeliveredAt,
    /* Admin list only: the money is in the seller's wallet. */ bool Released = false);

/// <summary>Where one product order stands for the seller's money.</summary>
public enum SaleStatus
{
    NewOrder,
    WaitingForDelivery,
    /// <summary>Delivered; waiting for the buyer to confirm.</summary>
    WaitingForBuyer,
    /// <summary>Wallet orders only: the money is in the seller's wallet.</summary>
    Available,
    /// <summary>Wallet orders only: the admin sent it to the seller directly.</summary>
    Paid,
    /// <summary>Cash on delivery orders only: the buyer received it.</summary>
    CashCollected
}

/// <summary>Total is the product price plus the delivery charge, all of which is the seller's.</summary>
public record SaleDto(
    Guid ApplicationId,
    string ProductTitle,
    string BuyerName,
    decimal Total,
    /// <summary>Null on orders placed before it was recorded.</summary>
    decimal? DeliveryCharge,
    bool FromWallet,
    SaleStatus Status,
    DateTime OrderedAt,
    DateTime? PaidAt);

/// <summary>A company's product sales: wallet money not yet released to it, and cash collected on delivery.</summary>
public record SalesDto(decimal Waiting, decimal CashCollected, IReadOnlyList<SaleDto> Orders);

public record WithdrawRequest(decimal Amount, string BankName, string AccountName, string AccountNumber);

/// <summary>The admin flags a request as Pending, Paid ("Done") or Rejected. The flag can be changed later.</summary>
public record ProcessWithdrawalRequest(WithdrawalStatus Status, string? Note);

public class WithdrawalQuery : PageQuery
{
    public WithdrawalStatus? Status { get; set; }
}

public class WithdrawValidator : AbstractValidator<WithdrawRequest>
{
    public const decimal Minimum = 10_000;

    public WithdrawValidator()
    {
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(Minimum).WithMessage($"The minimum withdrawal is NPR {Minimum:N0}.");
        RuleFor(x => x.BankName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.AccountName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.AccountNumber).NotEmpty().MaximumLength(40)
            .Matches(@"^\+?[0-9A-Za-z\s-]+$").WithMessage("Enter an account or phone number (digits, letters, spaces or dashes).");
    }
}

public class ProcessWithdrawalValidator : AbstractValidator<ProcessWithdrawalRequest>
{
    public ProcessWithdrawalValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Note).MaximumLength(300);
        RuleFor(x => x.Note).NotEmpty().When(x => x.Status == WithdrawalStatus.Rejected).WithMessage("Tell the user why the request was rejected.");
    }
}

public interface IWalletService
{
    Task<WalletDto> GetMineAsync(CancellationToken ct = default);

    /// <summary>Company: its product orders and the money from them.</summary>
    Task<SalesDto> GetSalesAsync(CancellationToken ct = default);

    /// <summary>Admin: wallet purchases.</summary>
    Task<IReadOnlyList<PurchaseDto>> ListPurchasesAsync(CancellationToken ct = default);

    Task<WithdrawalDto> RequestWithdrawalAsync(WithdrawRequest request, CancellationToken ct = default);

    Task<PagedResult<WithdrawalDto>> ListWithdrawalsAsync(WithdrawalQuery query, CancellationToken ct = default);
    Task<WithdrawalDto> ProcessWithdrawalAsync(Guid id, ProcessWithdrawalRequest request, CancellationToken ct = default);
}
