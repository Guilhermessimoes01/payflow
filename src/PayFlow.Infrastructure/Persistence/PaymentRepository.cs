using Microsoft.EntityFrameworkCore;
using PayFlow.Application.Payments;
using PayFlow.Domain.Payments;

namespace PayFlow.Infrastructure.Persistence;

public sealed class PaymentRepository(PaymentDbContext db) : IPaymentRepository
{
    public async Task AddAsync(Payment payment, CancellationToken ct) => await db.Payments.AddAsync(payment, ct);
    public Task<Payment?> GetByIdAsync(Guid id, CancellationToken ct) =>
        db.Payments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
    public Task<Payment?> GetByReferenceAsync(string reference, CancellationToken ct) =>
        db.Payments.AsNoTracking().FirstOrDefaultAsync(x => x.Reference == reference, ct);

    public async Task<(IReadOnlyCollection<Payment> Items, int Total)> ListAsync(
        string? status, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Payments.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (int.TryParse(status, out _)
                || !Enum.TryParse<PaymentStatus>(status, true, out var parsed)
                || !Enum.IsDefined(parsed))
            {
                throw new ArgumentException("Payment status is invalid.", nameof(status));
            }

            query = query.Where(x => x.Status == parsed);
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
