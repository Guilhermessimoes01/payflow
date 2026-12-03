namespace PayFlow.Domain.Payments;

public enum PaymentStatus
{
    Pending = 0,
    Approved = 1,
    Declined = 2,
    Failed = 3
}
