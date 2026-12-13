using BOF2.Domain.Enums;

namespace BOF2.Domain.Entities;

/// <summary>An individual's application (or claim) on a company post. One per person per post.</summary>
public class PostApplication
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid PostId { get; set; }
    public Post Post { get; set; } = null!;

    public Guid ApplicantId { get; set; }
    public AppUser Applicant { get; set; } = null!;

    public ApplicationKind Kind { get; set; }
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Pending;
    public string Message { get; set; } = string.Empty;

    /// <summary>Set when the accepted applicant claims payment; cleared when the company pays.</summary>
    public decimal? ClaimedAmount { get; set; }
    public string? ClaimNote { get; set; }
    public DateTime? ClaimedAt { get; set; }

    /// <summary>When the company approved the open claim. Only then does it go to the admin to be paid.</summary>
    public DateTime? ClaimApprovedAt { get; set; }

    /// <summary>Where the applicant wants to be paid (bank or mobile wallet), given with the claim.</summary>
    public string? PayoutMethod { get; set; }
    public string? PayoutAccountName { get; set; }
    public string? PayoutAccountNumber { get; set; }

    /// <summary>Product orders: price + delivery charge when ordered. Null when no price was set.</summary>
    public decimal? OrderTotal { get; set; }

    /// <summary>The delivery charge included in <see cref="OrderTotal"/>. It belongs to the seller.</summary>
    public decimal? DeliveryCharge { get; set; }

    /// <summary>Product orders: when the seller marked it delivered. The buyer then confirms receipt (Completed).</summary>
    public DateTime? DeliveredAt { get; set; }

    /// <summary>Product orders paid from the wallet; null means cash on delivery.</summary>
    public Purchase? Purchase { get; set; }

    public string? ClaimAttachmentUrl { get; set; }
    public string? ClaimAttachmentName { get; set; }

    /// <summary>Why the company turned down the last claim. Cleared when the applicant claims again.</summary>
    public string? ClaimDeclineReason { get; set; }

    /// <summary>When each side last opened the chat; newer messages from the other side count as unread.</summary>
    public DateTime? ApplicantReadAt { get; set; }
    public DateTime? CompanyReadAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<ApplicationMessage> Messages { get; set; } = new List<ApplicationMessage>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
