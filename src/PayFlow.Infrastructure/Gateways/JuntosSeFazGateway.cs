using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using PayFlow.Application.Payments;
using PayFlow.Domain.Payments;

namespace PayFlow.Infrastructure.Gateways;

public sealed class JuntosSeFazGateway(
    HttpClient httpClient,
    IConfiguration configuration,
    IHostEnvironment hostEnvironment) : IPaymentGateway
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly string _token = ResolveToken(configuration);

    public async Task<GatewayPaymentResult> CreatePaymentAsync(GatewayCreatePayment request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_token))
            throw new PaymentGatewayException("Juntos Se Faz token is not configured. Set JuntosSeFaz__Token.");

        using var message = new HttpRequestMessage(HttpMethod.Post, "payments");
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        var payload = new Dictionary<string, object?>
        {
            ["amount"] = request.Amount,
            ["currency"] = request.Currency,
            ["reference"] = request.Reference,
            ["method"] = request.Method,
            ["description"] = request.Description
        };
        var testStatus = GetDevelopmentTestStatus();
        if (testStatus is not null)
            payload["status"] = testStatus;
        message.Content = JsonContent.Create(payload);

        using var response = await httpClient.SendAsync(message, ct);
        var body = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            var safeReason = response.StatusCode == System.Net.HttpStatusCode.Unauthorized
                ? "Gateway authentication failed. Check the staging token."
                : $"Gateway returned HTTP {(int)response.StatusCode}.";
            throw new PaymentGatewayException(safeReason);
        }

        GatewayResponse? result;
        try { result = JsonSerializer.Deserialize<GatewayResponse>(body, JsonOptions); }
        catch (JsonException) { throw new PaymentGatewayException("Gateway returned an invalid response."); }

        if (result is null || string.IsNullOrWhiteSpace(result.Id))
            throw new PaymentGatewayException("Gateway response did not contain a payment ID.");

        return new GatewayPaymentResult(result.Id, result.Status ?? "pending", result.PixCode, result.Simulated);
    }

    private string? GetDevelopmentTestStatus()
    {
        var configuredStatus = configuration["JuntosSeFaz:TestStatus"];
        if (!hostEnvironment.IsDevelopment() || string.IsNullOrWhiteSpace(configuredStatus))
            return null;

        if (int.TryParse(configuredStatus, out _)
            || !Enum.TryParse<PaymentStatus>(configuredStatus, ignoreCase: true, out var status)
            || !Enum.IsDefined(status))
        {
            throw new PaymentGatewayException(
                "Juntos Se Faz test status must be Pending, Approved, Declined or Failed.");
        }

        return status.ToString().ToLowerInvariant();
    }

    private static string ResolveToken(IConfiguration configuration)
    {
        var configuredToken = configuration["JuntosSeFaz:Token"];
        if (!string.IsNullOrWhiteSpace(configuredToken))
            return configuredToken.Trim();

        return configuration["JUNTOSSEFAZ_TOKEN"]?.Trim() ?? string.Empty;
    }

    private sealed record GatewayResponse(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("pix_code")] string? PixCode,
        [property: JsonPropertyName("simulated")] bool Simulated);
}
