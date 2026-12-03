namespace PayFlow.Domain.Payments;

public sealed class Payment
{
    private Payment() { }

    public Guid Id { get; private set; }
    public string CustomerName { get; private set; } = string.Empty;
    public string CustomerEmail { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = "BRL";
    public PaymentMethod Method { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public string Reference { get; private set; } = string.Empty;
    public string? GatewayPaymentId { get; private set; }
    public PaymentStatus Status { get; private set; }
    public string? PixCode { get; private set; }
    public string? FailureReason { get; private set; }
    public bool Simulated { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static Payment Create(string customerName, string customerEmail, decimal amount,
        PaymentMethod method, string description)
    {
        if (!Enum.IsDefined(method)) throw new ArgumentOutOfRangeException(nameof(method), "Payment method is invalid.");
        if (string.IsNullOrWhiteSpace(customerName)) throw new ArgumentException("Customer name is required.");
        if (string.IsNullOrWhiteSpace(customerEmail)) throw new ArgumentException("Customer email is required.");
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "Amount must be greater than zero.");
        if (string.IsNullOrWhiteSpace(description)) throw new ArgumentException("Description is required.");

        var now = DateTimeOffset.UtcNow;
        return new Payment
        {
            Id = Guid.NewGuid(),
            CustomerName = customerName.Trim(),
            CustomerEmail = customerEmail.Trim().ToLowerInvariant(),
            Amount = decimal.Round(amount, 2, MidpointRounding.ToEven),
            Currency = "BRL",
            Method = method,
            Description = description.Trim(),
            Reference = $"PF-{Guid.NewGuid():N}",
            Status = PaymentStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void ApplyGatewayResult(string gatewayPaymentId, string status, string? pixCode, bool simulated)
    {
        GatewayPaymentId = gatewayPaymentId;
        PixCode = pixCode;
        Simulated = simulated;
        Status = status?.ToLowerInvariant() switch
        {
            "approved" => PaymentStatus.Approved,
            "declined" => PaymentStatus.Declined,
            "failed" => PaymentStatus.Failed,
            _ => PaymentStatus.Pending
        };
        FailureReason = Status == PaymentStatus.Failed ? "Gateway returned failed status." : null;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void MarkIntegrationFailure(string reason)
    {
        Status = PaymentStatus.Failed;
        FailureReason = string.IsNullOrWhiteSpace(reason) ? "Payment gateway integration failed." : reason[..Math.Min(reason.Length, 500)];
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}
