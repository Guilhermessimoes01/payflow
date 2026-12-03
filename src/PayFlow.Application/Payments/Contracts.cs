using System.ComponentModel.DataAnnotations;
using PayFlow.Domain.Payments;

namespace PayFlow.Application.Payments;

/// <summary>Dados necessários para criar um pagamento.</summary>
public sealed record CreatePaymentRequest
{
    [Required, StringLength(120, MinimumLength = 2)]
    public required string CustomerName { get; init; }

    [Required, EmailAddress, StringLength(180)]
    public required string CustomerEmail { get; init; }

    [Range(0.01, 999999999)]
    public required decimal Amount { get; init; }

    [Required]
    [EnumDataType(typeof(PaymentMethod))]
    public required PaymentMethod Method { get; init; }

    [Required, StringLength(250, MinimumLength = 2)]
    public required string Description { get; init; }
}

public sealed record PaymentResponse(
    Guid Id, string Reference, decimal Amount, string Currency, string Method,
    string Status, string? GatewayPaymentId, string? PixCode, string? FailureReason,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, bool Simulated);

public sealed record PaymentListResponse(IReadOnlyCollection<PaymentResponse> Items, int TotalCount);

public sealed record GatewayCreatePayment(
    decimal Amount, string Currency, string Reference, string Method, string Description);

public sealed record GatewayPaymentResult(
    string Id, string Status, string? PixCode, bool Simulated);

public interface IPaymentRepository
{
    Task AddAsync(Payment payment, CancellationToken cancellationToken);
    Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<Payment?> GetByReferenceAsync(string reference, CancellationToken cancellationToken);
    Task<(IReadOnlyCollection<Payment> Items, int Total)> ListAsync(string? status, int page, int pageSize, CancellationToken cancellationToken);
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IPaymentGateway
{
    Task<GatewayPaymentResult> CreatePaymentAsync(GatewayCreatePayment request, CancellationToken cancellationToken);
}

public interface IPaymentService
{
    Task<PaymentResponse> CreateAsync(CreatePaymentRequest request, CancellationToken cancellationToken);
    Task<PaymentResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<PaymentResponse?> GetByReferenceAsync(string reference, CancellationToken cancellationToken);
    Task<PaymentListResponse> ListAsync(string? status, int page, int pageSize, CancellationToken cancellationToken);
}

public sealed class PaymentGatewayException(string message) : Exception(message);
