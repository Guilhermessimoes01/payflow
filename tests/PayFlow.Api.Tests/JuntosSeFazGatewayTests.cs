using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using PayFlow.Application.Payments;
using PayFlow.Infrastructure.Gateways;
using Xunit;

namespace PayFlow.Api.Tests;

public sealed class JuntosSeFazGatewayTests
{
    [Fact]
    public async Task CreatePayment_UsesFallbackTokenAndDevelopmentTestStatus()
    {
        var handler = new CapturingHandler();
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            ["JuntosSeFaz:Token"] = " ",
            ["JUNTOSSEFAZ_TOKEN"] = "fallback-token",
            ["JuntosSeFaz:TestStatus"] = "approved"
        });
        var gateway = CreateGateway(handler, configuration, Environments.Development);

        await gateway.CreatePaymentAsync(CreateRequest(), CancellationToken.None);

        Assert.Equal("Bearer", handler.AuthorizationScheme);
        Assert.Equal("fallback-token", handler.AuthorizationParameter);
        Assert.Contains("\"status\":\"approved\"", handler.RequestBody);
    }

    [Fact]
    public async Task CreatePayment_DoesNotSendConfiguredTestStatusOutsideDevelopment()
    {
        var handler = new CapturingHandler();
        var configuration = BuildConfiguration(new Dictionary<string, string?>
        {
            ["JuntosSeFaz:Token"] = "staging-token",
            ["JuntosSeFaz:TestStatus"] = "approved"
        });
        var gateway = CreateGateway(handler, configuration, Environments.Production);

        await gateway.CreatePaymentAsync(CreateRequest(), CancellationToken.None);

        Assert.DoesNotContain("\"status\"", handler.RequestBody);
    }

    private static JuntosSeFazGateway CreateGateway(
        CapturingHandler handler,
        IConfiguration configuration,
        string environmentName)
    {
        var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("https://gateway.test/api/v1/")
        };
        return new JuntosSeFazGateway(client, configuration, new TestHostEnvironment(environmentName));
    }

    private static IConfiguration BuildConfiguration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static GatewayCreatePayment CreateRequest() =>
        new(10m, "BRL", "PF-test", "pix", "Test payment");

    private sealed class CapturingHandler : HttpMessageHandler
    {
        public string? AuthorizationScheme { get; private set; }
        public string? AuthorizationParameter { get; private set; }
        public string RequestBody { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            AuthorizationScheme = request.Headers.Authorization?.Scheme;
            AuthorizationParameter = request.Headers.Authorization?.Parameter;
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent(
                    """{"id":"payments_test","status":"pending","simulated":true}""",
                    Encoding.UTF8,
                    "application/json")
            };
        }
    }

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "PayFlow.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
