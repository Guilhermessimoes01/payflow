using PayFlow.Domain.Payments;

namespace PayFlow.Application.Payments;

public sealed class PaymentService(IPaymentRepository repository, IPaymentGateway gateway) : IPaymentService
{
    public async Task<PaymentResponse> CreateAsync(CreatePaymentRequest request, CancellationToken cancellationToken)
    {
        var payment = Payment.Create(request.CustomerName, request.CustomerEmail, request.Amount,
            request.Method, request.Description);

        // Persist locally first: the gateway staging API does not persist transactions.
        await repository.AddAsync(payment, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);

        GatewayPaymentResult gatewayResult;
        try
        {
            gatewayResult = await gateway.CreatePaymentAsync(
                new GatewayCreatePayment(payment.Amount, payment.Currency, payment.Reference,
                    ToGatewayMethod(payment.Method), payment.Description), cancellationToken);
        }
        catch (PaymentGatewayException ex)
        {
            payment.MarkIntegrationFailure(ex.Message);
            await repository.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        catch (HttpRequestException)
        {
            payment.MarkIntegrationFailure("Payment gateway is unavailable.");
            await repository.SaveChangesAsync(CancellationToken.None);
            throw new PaymentGatewayException("Payment gateway is unavailable.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            payment.MarkIntegrationFailure("Payment gateway request timed out.");
            await repository.SaveChangesAsync(CancellationToken.None);
            throw new PaymentGatewayException("Payment gateway request timed out.");
        }
        catch (OperationCanceledException)
        {
            payment.MarkIntegrationFailure("Payment request was cancelled by the client.");
            await repository.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        payment.ApplyGatewayResult(gatewayResult.Id, gatewayResult.Status, gatewayResult.PixCode, gatewayResult.Simulated);
        await repository.SaveChangesAsync(CancellationToken.None);
        return Map(payment);
    }

    public async Task<PaymentResponse?> GetByIdAsync(Guid id, CancellationToken ct) =>
        (await repository.GetByIdAsync(id, ct)) is { } p ? Map(p) : null;

    public async Task<PaymentResponse?> GetByReferenceAsync(string reference, CancellationToken ct) =>
        (await repository.GetByReferenceAsync(reference, ct)) is { } p ? Map(p) : null;

    public async Task<PaymentListResponse> ListAsync(string? status, int page, int pageSize, CancellationToken ct)
    {
        var result = await repository.ListAsync(status, page, pageSize, ct);
        return new PaymentListResponse(result.Items.Select(Map).ToArray(), result.Total);
    }

    private static string ToGatewayMethod(PaymentMethod method) => method switch
    {
        PaymentMethod.Pix => "pix",
        PaymentMethod.CreditCard => "credit_card",
        PaymentMethod.DebitCard => "debit_card",
        _ => throw new ArgumentOutOfRangeException(nameof(method))
    };

    private static PaymentResponse Map(Payment p) => new(
        p.Id, p.Reference, p.Amount, p.Currency, p.Method.ToString(), p.Status.ToString(),
        p.GatewayPaymentId, p.PixCode, p.FailureReason, p.CreatedAt, p.UpdatedAt, p.Simulated);
}
