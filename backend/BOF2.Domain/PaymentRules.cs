namespace BOF2.Domain;

public static class PaymentRules
{
    /// <summary>
    /// Who settles payment claims. False (now): admins pay or decline claims from the admin dashboard.
    /// True: the company that posted the job pays its own applicants. Flip to true to bring that back.
    /// </summary>
    public static readonly bool CompanyPaysClaims = false;

    /// <summary>
    /// Wallet orders: the money is added to the seller's wallet once the buyer confirms receipt, or this many
    /// days after delivery if the buyer says nothing.
    /// </summary>
    public const int SellerPayoutWaitDays = 3;

    /// <summary>
    /// Advertisement posts are prepaid: creators × pay each, plus this share for the platform. The post is
    /// published only after an admin confirms the money arrived. Creators see only their pay.
    /// </summary>
    public const decimal PlatformFeeRate = 0.15m;

    public static decimal PlatformFee(decimal budget) =>
        Math.Round(budget * PlatformFeeRate, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Product posts: a fixed fee paid to the platform before the post is published, verified the same way.
    /// </summary>
    public const decimal ProductListingFee = 500;

    // Claim flow: the individual claims with a proof photo → the company approves → the admin pays into the wallet.
}
