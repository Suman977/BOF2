namespace BOF2.Domain.Entities;

/// <summary>How companies pay the platform: the admin's QR code. A single row (<see cref="SingletonId"/>).</summary>
public class PaymentSettings
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;
    public string? QrImageUrl { get; set; }
    public string? AccountName { get; set; }
    public string? Instructions { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
