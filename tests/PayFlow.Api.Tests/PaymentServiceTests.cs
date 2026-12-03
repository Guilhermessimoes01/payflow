using PayFlow.Application.Payments;
using PayFlow.Domain.Payments;
using Xunit;

namespace PayFlow.Api.Tests;

public sealed class PaymentServiceTests
{
    [Theory]
    [InlineData("pending", PaymentStatus.Pending)]
    [InlineData("approved", PaymentStatus.Approved)]
    [InlineData("declined", PaymentStatus.Declined)]
    [InlineData("failed", PaymentStatus.Failed)]
    public async Task Create_MapsGatewayStatusAndSimulation(
        string gatewayStatus,
        PaymentStatus expectedStatus)
    {
        var repository = new PaymentRepositoryStub();
        var gateway = new PaymentGatewayStub((_, _) =>
            Task.FromResult(new GatewayPaymentResult("payments_test", gatewayStatus, "SIMULATED", true)));
        var service = new PaymentService(repository, gateway);

        var response = await service.CreateAsync(CreateRequest(), CancellationToken.None);

        Assert.Equal(expectedStatus.ToString(), response.Status);
        Assert.True(response.Simulated);
        Assert.Equal(PaymentStatus.Pending, repository.PaymentBeforeGatewayStatus);
        Assert.Equal(2, repository.SaveCount);
    }

    [Fact]
    public async Task Create_WhenGatewayFails_PersistsFailedPayment()
    {
        var repository = new PaymentRepositoryStub();
        var gateway = new PaymentGatewayStub((_, _) =>
            Task.FromException<GatewayPaymentResult>(new PaymentGatewayException("Gateway unavailable.")));
        var service = new PaymentService(repository, gateway);

        await Assert.ThrowsAsync<PaymentGatewayException>(() =>
            service.CreateAsync(CreateRequest(), CancellationToken.None));

        Assert.Equal(PaymentStatus.Failed, repository.Payment!.Status);
        Assert.Equal("Gateway unavailable.", repository.Payment.FailureReason);
        Assert.Equal(2, repository.SaveCount);
    }

    [Fact]
    public async Task Create_WhenGatewayTimesOut_PersistsFailedPaymentAndReturnsGatewayException()
    {
        var repository = new PaymentRepositoryStub();
        var gateway = new PaymentGatewayStub((_, _) =>
            Task.FromException<GatewayPaymentResult>(new TaskCanceledException()));
        var service = new PaymentService(repository, gateway);

        var exception = await Assert.ThrowsAsync<PaymentGatewayException>(() =>
            service.CreateAsync(CreateRequest(), CancellationToken.None));

        Assert.Contains("timed out", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(PaymentStatus.Failed, repository.Payment!.Status);
        Assert.Equal(2, repository.SaveCount);
    }

    [Fact]
    public async Task Create_WhenClientCancels_PersistsFailureAndPropagatesCancellation()
    {
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();
        var repository = new PaymentRepositoryStub();
        var gateway = new PaymentGatewayStub((_, ct) =>
            Task.FromException<GatewayPaymentResult>(new OperationCanceledException(ct)));
        var service = new PaymentService(repository, gateway);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.CreateAsync(CreateRequest(), cancellationSource.Token));

        Assert.Equal(PaymentStatus.Failed, repository.Payment!.Status);
        Assert.Equal("Payment request was cancelled by the client.", repository.Payment.FailureReason);
        Assert.Equal(2, repository.SaveCount);
    }

    private static CreatePaymentRequest CreateRequest() => new()
    {
        CustomerName = "Maria Silva",
        CustomerEmail = "maria@example.com",
        Amount = 149.90m,
        Method = PaymentMethod.Pix,
        Description = "Pedido de teste"
    };

    private sealed class PaymentRepositoryStub : IPaymentRepository
    {
        public Payment? Payment { get; private set; }
        public PaymentStatus? PaymentBeforeGatewayStatus { get; private set; }
        public int SaveCount { get; private set; }

        public Task AddAsync(Payment payment, CancellationToken cancellationToken)
        {
            Payment = payment;
            return Task.CompletedTask;
        }

        public Task<Payment?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<Payment?>(null);

        public Task<Payment?> GetByReferenceAsync(string reference, CancellationToken cancellationToken) =>
            Task.FromResult<Payment?>(null);

        public Task<(IReadOnlyCollection<Payment> Items, int Total)> ListAsync(
            string? status, int page, int pageSize, CancellationToken cancellationToken) =>
            Task.FromResult<(IReadOnlyCollection<Payment>, int)>((Array.Empty<Payment>(), 0));

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveCount++;
            if (SaveCount == 1)
                PaymentBeforeGatewayStatus = Payment?.Status;
            return Task.CompletedTask;
        }
    }

    private sealed class PaymentGatewayStub(
        Func<GatewayCreatePayment, CancellationToken, Task<GatewayPaymentResult>> createPayment) : IPaymentGateway
    {
        public Task<GatewayPaymentResult> CreatePaymentAsync(
            GatewayCreatePayment request, CancellationToken cancellationToken) =>
            createPayment(request, cancellationToken);
    }
}
