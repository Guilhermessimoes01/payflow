using Xunit;
using PayFlow.Domain.Payments;

namespace PayFlow.Domain.Tests;

public sealed class PaymentTests
{
    [Fact]
    public void Create_WithValidData_ShouldCreatePendingPayment()
    {
        var payment = Payment.Create("Maria Silva", "MARIA@example.com", 89.90m,
            PaymentMethod.Pix, "Pedido #123");

        Assert.NotEqual(Guid.Empty, payment.Id);
        Assert.Equal("maria@example.com", payment.CustomerEmail);
        Assert.Equal(89.90m, payment.Amount);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        Assert.StartsWith("PF-", payment.Reference);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_WithInvalidAmount_ShouldThrow(decimal amount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Payment.Create("Maria", "maria@example.com", amount, PaymentMethod.Pix, "Pedido"));
    }

    [Fact]
    public void ApplyGatewayResult_ShouldUpdateGatewayDataAndStatus()
    {
        var payment = Payment.Create("Maria", "maria@example.com", 50m,
            PaymentMethod.Pix, "Pedido");

        payment.ApplyGatewayResult("payments_test_123", "approved", "PIX-DEMO", simulated: true);

        Assert.Equal("payments_test_123", payment.GatewayPaymentId);
        Assert.Equal("PIX-DEMO", payment.PixCode);
        Assert.Equal(PaymentStatus.Approved, payment.Status);
        Assert.True(payment.Simulated);
    }

    [Fact]
    public void Create_WithUndefinedPaymentMethod_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Payment.Create("Maria", "maria@example.com", 50m, (PaymentMethod)99, "Pedido"));
    }

    [Fact]
    public void ApplyGatewayResult_WithFailedStatus_ShouldSetFailed()
    {
        var payment = Payment.Create("Maria", "maria@example.com", 50m,
            PaymentMethod.Pix, "Pedido");

        payment.ApplyGatewayResult("payments_test_123", "failed", null, simulated: true);

        Assert.Equal(PaymentStatus.Failed, payment.Status);
        Assert.Equal("Gateway returned failed status.", payment.FailureReason);
        Assert.True(payment.Simulated);
    }
}
