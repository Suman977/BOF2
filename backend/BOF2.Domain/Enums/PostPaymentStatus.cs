namespace BOF2.Domain.Enums;

/// <summary>Where an advertisement post stands with the money the company pays the platform up front.</summary>
public enum PostPaymentStatus
{
    /// <summary>Product posts, and advertisements made before prepayment existed. Published.</summary>
    NotRequired = 0,
    /// <summary>The company sent a transaction ID; an admin has to check the money arrived. Not published.</summary>
    Pending = 1,
    /// <summary>The admin confirmed the money. Published.</summary>
    Verified = 2,
    /// <summary>The admin could not confirm it. Not published until the company sends it again.</summary>
    Rejected = 3,
}
