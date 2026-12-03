using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PayFlow.Application.Payments;
using PayFlow.Infrastructure.Gateways;
using PayFlow.Infrastructure.Persistence;

namespace PayFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=payflow;Username=payflow;Password=payflow_dev";

        services.AddDbContext<PaymentDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IPaymentRepository, PaymentRepository>();
        services.AddHttpClient<IPaymentGateway, JuntosSeFazGateway>(client =>
        {
            client.BaseAddress = new Uri(configuration["JuntosSeFaz:BaseUrl"]
                ?? "https://www.juntosefaz.com.br/gateway/api/v1/");
            client.Timeout = TimeSpan.FromSeconds(15);
        });
        return services;
    }
}
