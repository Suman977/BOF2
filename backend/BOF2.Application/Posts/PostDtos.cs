using BOF2.Application.Common;
using BOF2.Domain.Enums;

namespace BOF2.Application.Posts;

public class PostQuery : PageQuery
{
    public string? Search { get; set; }
    public PostType? Type { get; set; }
    public string? Province { get; set; }
    public string? District { get; set; }
    public string? LocalLevel { get; set; }
    public Guid? AuthorId { get; set; }
}

/// <summary>The post form (create and edit). Bound from multipart/form-data; the image is passed separately.</summary>
public class PostFormRequest
{
    public PostType Type { get; set; }
    /// <summary>Required for Type 1, ignored for Type 2.</summary>
    public PostOption? Option { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool AcceptsMale { get; set; }
    public bool AcceptsFemale { get; set; }
    public int MinimumNumber { get; set; }
    public decimal MaximumPayment { get; set; }
    public string ContactNumber { get; set; } = string.Empty;
    public string WitnessContactNumber { get; set; } = string.Empty;
    public string? SocialMediaIds { get; set; }
    public bool IsFromAnywhere { get; set; }
    public string? Province { get; set; }
    public string? District { get; set; }
    public string? LocalLevel { get; set; }
    public string Requirement { get; set; } = string.Empty;

    /// <summary>
    /// Edit only: the existing photo URLs to keep, in order. Absent means "leave the photos alone".
    /// New files (sent as <c>newMedia</c>) are added after these; the first photo overall is the main one.
    /// </summary>
    public List<string>? KeepMedia { get; set; }

    /// <summary>Edit only: drop the current video without uploading a new one.</summary>
    public bool RemoveVideo { get; set; }

    /// <summary>
    /// Advertisement posts: the ID of the payment made to the admin's QR code. Needed to create one, and again
    /// after the admin rejects a payment.
    /// </summary>
    public string? TransactionId { get; set; }
}

public record PostDto(
    Guid Id,
    PostType Type,
    PostOption? Option,
    string Title,
    string? MediaUrl,
    IReadOnlyList<string> ExtraMediaUrls,
    string? VideoUrl,
    bool AcceptsMale,
    bool AcceptsFemale,
    int MinimumNumber,
    decimal MaximumPayment,
    string? ContactNumber,
    string? WitnessContactNumber,
    string? SocialMediaIds,
    bool IsFromAnywhere,
    string? Province,
    string? District,
    string? LocalLevel,
    string Requirement,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    AuthorDto Author,
    IReadOnlyDictionary<ReactionType, int> ReactionCounts,
    ReactionType? MyReaction,
    int FeedbackCount,
    int ApplicationCount,
    /// <summary>Most applications this post takes (Type 1: people needed × 5); null = no limit.</summary>
    int? ApplicationLimit,
    /// <summary>The limit is reached: hidden from the feed for everyone but its company and admins, and no new applications.</summary>
    bool IsClosed,
    MyApplicationDto? MyApplication,
    /// <summary>The prepayment, for the company that posted it and admins only; null when the post needs none.</summary>
    PostPaymentDto? Payment);

public record PostPaymentDto(
    PostPaymentStatus Status,
    decimal Budget,
    decimal Fee,
    decimal Total,
    string? TransactionId,
    DateTime? SubmittedAt,
    DateTime? ReviewedAt,
    string? RejectReason);

public record MyApplicationDto(Guid Id, ApplicationStatus Status, decimal? ClaimedAmount, decimal PaidAmount, string? ClaimDeclineReason, DateTime? ClaimApprovedAt, DateTime? DeliveredAt);
