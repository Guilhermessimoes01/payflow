using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Configuration;
using PayFlow.Application.Payments;

namespace PayFlow.Infrastructure.Gateways;

public sealed class JuntosSeFazGateway(HttpClient httpClient, IConfiguration configuration) : IPaymentGateway
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly string _token = configuration["JuntosSeFaz:Token"]
        ?? configuration["JUNTOSSEFAZ_TOKEN"]
        ?? string.Empty;

    public async Task<GatewayPaymentResult> CreatePaymentAsync(GatewayCreatePayment request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_token))
            throw new PaymentGatewayException("Juntos Se Faz token is not configured. Set JUNTOSSEFAZ_TOKEN.");

        using var message = new HttpRequestMessage(HttpMethod.Post, "payments");
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);
        message.Content = JsonContent.Create(new
        {
            amount = request.Amount,
            currency = request.Currency,
            reference = request.Reference,
            method = request.Method,
            description = request.Description
        });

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

    private sealed record GatewayResponse(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("pix_code")] string? PixCode,
        [property: JsonPropertyName("simulated")] bool Simulated);
}
