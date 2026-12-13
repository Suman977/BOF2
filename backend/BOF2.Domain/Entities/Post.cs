using BOF2.Domain.Enums;

namespace BOF2.Domain.Entities;

public class Post
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid AuthorId { get; set; }
    public AppUser Author { get; set; } = null!;

    public PostType Type { get; set; }

    /// <summary>A or B, chosen on Type 1 posts only. Null on Type 2 and on Type 1 posts made before the choice existed.</summary>
    public PostOption? Option { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? MediaUrl { get; set; }

    /// <summary>More photos after <see cref="MediaUrl"/> (Sell Your Products posts), joined with '|'.</summary>
    public string? ExtraMediaUrls { get; set; }

    /// <summary>One short video (up to 20 seconds).</summary>
    public string? VideoUrl { get; set; }

    /// <summary>Advertisement posts: social media IDs the company mentioned.</summary>
    public string? SocialMediaIds { get; set; }
    public GenderPreference GenderPreference { get; set; }
    public int MinimumNumber { get; set; }
    public decimal MaximumPayment { get; set; }

    public string? ContactNumber { get; set; }

    /// <summary>Number of a witness who can vouch for the post (digits only).</summary>
    public string? WitnessContactNumber { get; set; }

    /// <summary>When true, Province/District are ignored ("From Anywhere").</summary>
    public bool IsFromAnywhere { get; set; }
    public string? Province { get; set; }
    public string? District { get; set; }
    public string? LocalLevel { get; set; }

    public string Requirement { get; set; } = string.Empty;

    public PostPaymentStatus PaymentStatus { get; set; }

    /// <summary>What the company paid up front: creator budget plus the platform fee.</summary>
    public decimal PaymentAmount { get; set; }

    /// <summary>The platform's share of <see cref="PaymentAmount"/>.</summary>
    public decimal FeeAmount { get; set; }
    public string? PaymentTransactionId { get; set; }
    public DateTime? PaymentSubmittedAt { get; set; }
    public DateTime? PaymentReviewedAt { get; set; }
    public string? PaymentRejectReason { get; set; }

    /// <summary>For an advertisement this is reset when the admin verifies the payment, i.e. when it is published.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public ICollection<Reaction> Reactions { get; set; } = new List<Reaction>();
    public ICollection<Feedback> Feedbacks { get; set; } = new List<Feedback>();
    public ICollection<PostApplication> Applications { get; set; } = new List<PostApplication>();
}
