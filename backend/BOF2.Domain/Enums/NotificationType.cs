namespace BOF2.Domain.Enums;

public enum NotificationType
{
    ApplicationReceived = 1,
    ApplicationAccepted = 2,
    ApplicationRejected = 3,
    NewMessage = 4,
    PaymentReceived = 5,
    WithdrawalRequested = 6,
    WithdrawalPaid = 7,
    WithdrawalRejected = 8,
    PaymentClaimed = 9,
    Invitation = 10,
    ClaimDeclined = 11,
    VacancyApplicationAccepted = 12,
    VacancyApplicationRejected = 13,
    ClaimApproved = 14,
    OrderPlaced = 15,
    OrderAccepted = 16,
    OrderDeclined = 17,
    OrderDelivered = 18,
    OrderCompleted = 19,
    PostPaymentSubmitted = 20,
    PostPublished = 21,
    PostPaymentRejected = 22
}
