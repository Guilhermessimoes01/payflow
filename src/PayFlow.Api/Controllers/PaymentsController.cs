using Microsoft.AspNetCore.Mvc;
using PayFlow.Application.Payments;
using PayFlow.Domain.Payments;

namespace PayFlow.Api.Controllers;

[ApiController]
[Route("api/payments")]
[Produces("application/json")]
public sealed class PaymentsController(IPaymentService paymentService) : ControllerBase
{
    /// <summary>Creates a payment using the Juntos Se Faz staging gateway.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Create([FromBody] CreatePaymentRequest request, CancellationToken ct)
    {
        try
        {
            var payment = await paymentService.CreateAsync(request, ct);
            return CreatedAtAction(nameof(GetById), new { id = payment.Id }, payment);
        }
        catch (PaymentGatewayException ex)
        {
            return Problem(title: "Payment gateway error", detail: ex.Message,
                statusCode: StatusCodes.Status502BadGateway);
        }
    }

    /// <summary>Lists locally stored payments. Supports status and pagination filters.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PaymentListResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaymentListResponse>> List(
        [FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return BadRequest(new
            {
                message = "page must be >= 1, pageSize must be between 1 and 100, and the offset must be valid."
            });
        if (!string.IsNullOrWhiteSpace(status)
            && (int.TryParse(status, out _)
                || !Enum.TryParse<PaymentStatus>(status, ignoreCase: true, out var parsedStatus)
                || !Enum.IsDefined(parsedStatus)))
        {
            return BadRequest(new
            {
                message = "status must be Pending, Approved, Declined or Failed."
            });
        }
        var result = await paymentService.ListAsync(status, page, pageSize, ct);
        return Ok(result);
    }

    /// <summary>Gets a locally stored payment by its internal ID.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentResponse>> GetById(Guid id, CancellationToken ct)
    {
        var payment = await paymentService.GetByIdAsync(id, ct);
        return payment is null ? NotFound() : Ok(payment);
    }

    /// <summary>Gets a locally stored payment by its reference.</summary>
    [HttpGet("reference/{reference}")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentResponse>> GetByReference(string reference, CancellationToken ct)
    {
        var payment = await paymentService.GetByReferenceAsync(reference, ct);
        return payment is null ? NotFound() : Ok(payment);
    }
}
