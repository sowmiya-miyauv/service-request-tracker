using Microsoft.AspNetCore.Mvc;
using ServiceRequestTracker.Api.DTOs;
using ServiceRequestTracker.Api.Enums;
using ServiceRequestTracker.Api.Services;

namespace ServiceRequestTracker.Api.Controllers;

[ApiController]
[Route("api/requests")]
[Produces("application/json", "application/problem+json")]
public class ServiceRequestsController : ControllerBase
{
    private const string InvalidStatusMessage = "Status must be Open, InProgress or Resolved.";
    private const string NotFoundMessage = "The requested service request was not found.";

    private readonly IServiceRequestService _service;

    public ServiceRequestsController(IServiceRequestService service)
    {
        _service = service;
    }

    [HttpPost]
    [ProducesResponseType(typeof(ServiceRequestResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ServiceRequestResponseDto>> Create(
        [FromBody] CreateServiceRequestDto dto,
        CancellationToken cancellationToken)
    {
        var created = await _service.CreateAsync(dto, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ServiceRequestResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<ServiceRequestResponseDto>>> GetAll(
        [FromQuery] string? status = null,
        CancellationToken cancellationToken = default)
    {
        RequestStatus? parsedStatus = null;

        // Parse query parameter manually so numeric values like ?status=0 are rejected cleanly.
        if (Request.Query.ContainsKey("status"))
        {
            if (Request.Query["status"].Count != 1 || !TryParseStrictStatus(status, out var validated))
            {
                ModelState.AddModelError("status", InvalidStatusMessage);
                return ValidationProblem(ModelState);
            }

            parsedStatus = validated;
        }

        var requests = await _service.GetAllAsync(parsedStatus, cancellationToken);
        return Ok(requests);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ServiceRequestResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceRequestResponseDto>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var request = await _service.GetByIdAsync(id, cancellationToken);
        if (request is null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Detail = NotFoundMessage
            });
        }

        return Ok(request);
    }

    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(typeof(ServiceRequestResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceRequestResponseDto>> UpdateStatus(
        int id,
        [FromBody] UpdateRequestStatusDto dto,
        CancellationToken cancellationToken)
    {
        var result = await _service.UpdateStatusAsync(id, dto.Status!.Value, cancellationToken);

        return result.Status switch
        {
            ServiceResultStatus.Success => Ok(result.Data),
            ServiceResultStatus.NotFound => NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Detail = result.ErrorMessage
            }),
            ServiceResultStatus.ValidationError => BadRequest(new ValidationProblemDetails(
                new Dictionary<string, string[]>
                {
                    ["status"] = [result.ErrorMessage!]
                })
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid status transition.",
                Detail = result.ErrorMessage
            }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    private static bool TryParseStrictStatus(string? value, out RequestStatus status)
    {
        status = default;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        // Reject numeric strings (e.g., "0", "-1") and comma-separated enum flags.
        if (trimmed.Any(c => !char.IsLetter(c)))
        {
            return false;
        }

        return Enum.TryParse(trimmed, ignoreCase: true, out status) && Enum.IsDefined(status);
    }
}
