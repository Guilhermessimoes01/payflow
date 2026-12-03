using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PayFlow.Application.Payments;
using Xunit;

namespace PayFlow.Api.Tests;

public sealed class PaymentsApiTests
{
    [Fact]
    public async Task Create_WithValidRequest_Returns201AndSimulationFlag()
    {
        using var factory = new PaymentsApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/payments", new
        {
            customerName = "Maria Silva",
            customerEmail = "maria@example.com",
            amount = 149.90m,
            method = "Pix",
            description = "Pedido de teste"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var payment = await response.Content.ReadFromJsonAsync<PaymentResponse>();
        Assert.NotNull(payment);
        Assert.True(payment.Simulated);
    }

    [Fact]
    public async Task Create_WithUndefinedNumericMethod_Returns400()
    {
        using var factory = new PaymentsApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/api/payments", JsonContent.Create(new
        {
            customerName = "Maria Silva",
            customerEmail = "maria@example.com",
            amount = 149.90m,
            method = 99,
            description = "Pedido de teste"
        }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithInvalidAmount_Returns400()
    {
        using var factory = new PaymentsApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/payments", new
        {
            customerName = "Maria Silva",
            customerEmail = "maria@example.com",
            amount = 0,
            method = "Pix",
            description = "Pedido de teste"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WhenGatewayFails_Returns502ProblemDetails()
    {
        using var factory = new PaymentsApiFactory();
        factory.PaymentService.FailCreate = true;
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/payments", new
        {
            customerName = "Maria Silva",
            customerEmail = "maria@example.com",
            amount = 149.90m,
            method = "Pix",
            description = "Pedido de teste"
        });

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(StatusCodes.Status502BadGateway, problem.Status);
    }

    [Theory]
    [InlineData("?page=0&pageSize=20", HttpStatusCode.BadRequest)]
    [InlineData("?page=1&pageSize=101", HttpStatusCode.BadRequest)]
    [InlineData("?page=2147483647&pageSize=100", HttpStatusCode.BadRequest)]
    [InlineData("?status=99", HttpStatusCode.BadRequest)]
    [InlineData("?status=Unknown", HttpStatusCode.BadRequest)]
    [InlineData("?page=2&pageSize=10&status=Approved", HttpStatusCode.OK)]
    public async Task List_ValidatesFiltersAndPagination(string query, HttpStatusCode expectedStatus)
    {
        using var factory = new PaymentsApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/payments{query}");

        Assert.Equal(expectedStatus, response.StatusCode);
        if (expectedStatus == HttpStatusCode.OK)
        {
            Assert.Equal("Approved", factory.PaymentService.LastListRequest?.Status);
            Assert.Equal(2, factory.PaymentService.LastListRequest?.Page);
            Assert.Equal(10, factory.PaymentService.LastListRequest?.PageSize);
            Assert.NotNull(await response.Content.ReadFromJsonAsync<PaymentListResponse>());
        }
    }

    [Fact]
    public async Task GetById_WhenMissing_Returns404()
    {
        using var factory = new PaymentsApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/payments/00000000-0000-0000-0000-000000000001");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private sealed class PaymentsApiFactory : WebApplicationFactory<Program>
    {
        public PaymentServiceStub PaymentService { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IPaymentService>();
                services.AddSingleton<IPaymentService>(PaymentService);
            });
        }
    }

    private sealed class PaymentServiceStub : IPaymentService
    {
        private static readonly PaymentResponse ExistingPayment = new(
            Guid.Parse("00000000-0000-0000-0000-000000000002"),
            "PF-test", 149.90m, "BRL", "Pix", "Pending", "payments_test", "SIMULATED",
            null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, true);

        public (string? Status, int Page, int PageSize)? LastListRequest { get; private set; }
        public bool FailCreate { get; set; }

        public Task<PaymentResponse> CreateAsync(CreatePaymentRequest request, CancellationToken cancellationToken) =>
            FailCreate
                ? Task.FromException<PaymentResponse>(new PaymentGatewayException("Gateway unavailable."))
                : Task.FromResult(ExistingPayment);

        public Task<PaymentResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult<PaymentResponse?>(null);

        public Task<PaymentResponse?> GetByReferenceAsync(string reference, CancellationToken cancellationToken) =>
            Task.FromResult<PaymentResponse?>(null);

        public Task<PaymentListResponse> ListAsync(string? status, int page, int pageSize, CancellationToken cancellationToken)
        {
            LastListRequest = (status, page, pageSize);
            return Task.FromResult(new PaymentListResponse(Array.Empty<PaymentResponse>(), 0));
        }
    }
}
