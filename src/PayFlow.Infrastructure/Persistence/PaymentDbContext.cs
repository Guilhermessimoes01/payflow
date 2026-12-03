using Microsoft.EntityFrameworkCore;
using PayFlow.Domain.Payments;

namespace PayFlow.Infrastructure.Persistence;

public sealed class PaymentDbContext(DbContextOptions<PaymentDbContext> options) : DbContext(options)
{
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var payment = modelBuilder.Entity<Payment>();
        payment.ToTable("payments");
        payment.HasKey(x => x.Id);
        payment.Property(x => x.CustomerName).HasMaxLength(120).IsRequired();
        payment.Property(x => x.CustomerEmail).HasMaxLength(180).IsRequired();
        payment.Property(x => x.Amount).HasPrecision(18, 2);
        payment.Property(x => x.Currency).HasMaxLength(3).IsRequired();
        payment.Property(x => x.Description).HasMaxLength(250).IsRequired();
        payment.Property(x => x.Reference).HasMaxLength(40).IsRequired();
        payment.HasIndex(x => x.Reference).IsUnique();
        payment.Property(x => x.GatewayPaymentId).HasMaxLength(100);
        payment.Property(x => x.FailureReason).HasMaxLength(500);
        payment.Property(x => x.Method).HasConversion<string>().HasMaxLength(30);
        payment.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
        payment.Property(x => x.Simulated).HasDefaultValue(false).IsRequired();
        payment.HasIndex(x => x.CreatedAt);
    }
}
