using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiceRequestTracker.Api.Constants;
using ServiceRequestTracker.Api.DTOs;
using ServiceRequestTracker.Api.Enums;
using ServiceRequestTracker.Api.Services;

namespace ServiceRequestTracker.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/requests")]
[Produces("application/json", "application/problem+json")]
public class ServiceRequestsController : ControllerBase
{
    private const string InvalidStatusMessage = "Status must be Open, InProgress or Resolved.";

    private readonly IServiceRequestService _service;

    public ServiceRequestsController(IServiceRequestService service)
    {
        _service = service;
    }

    [HttpPost]
    [Authorize(Roles = Roles.Employee)]
    [ProducesResponseType(typeof(ServiceRequestResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ServiceRequestResponseDto>> Create(
        [FromBody] CreateServiceRequestDto dto,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = "Authentication is required to create a service request."
            });
        }

        var result = await _service.CreateAsync(dto, userId, cancellationToken);
        return result.Status switch
        {
            ServiceResultStatus.Success => CreatedAtAction(
                nameof(GetById),
                new { id = result.Data!.Id },
                result.Data),
            ServiceResultStatus.ValidationError => BadRequest(new ValidationProblemDetails(
                new Dictionary<string, string[]>
                {
                    ["categoryId"] = [result.ErrorMessage!]
                })
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "One or more validation errors occurred.",
                Detail = result.ErrorMessage
            }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ServiceRequestResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<ServiceRequestResponseDto>>> GetAll(
        [FromQuery] ServiceRequestQueryDto query,
        CancellationToken cancellationToken = default)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = "Authentication is required to view service requests."
            });
        }

        RequestStatus? parsedStatus = null;

        // Parse query parameter manually so numeric values like ?status=0 are rejected cleanly.
        if (Request.Query.ContainsKey("status"))
        {
            if (Request.Query["status"].Count != 1 || !TryParseStrictStatus(query.Status, out var validated))
            {
                ModelState.AddModelError("status", InvalidStatusMessage);
            }
            else
            {
                parsedStatus = validated;
            }
        }

        int? parsedCategoryId = null;

        if (Request.Query.ContainsKey("categoryId"))
        {
            if (Request.Query["categoryId"].Count != 1 ||
                !int.TryParse(query.CategoryId, out var validCategoryId) ||
                validCategoryId <= 0)
            {
                ModelState.AddModelError("categoryId", "Category ID must be a positive integer.");
            }
            else
            {
                parsedCategoryId = validCategoryId;
            }
        }

        string? normalizedSearch = null;

        if (Request.Query.ContainsKey("search"))
        {
            if (Request.Query["search"].Count != 1)
            {
                ModelState.AddModelError("search", "Only a single search query parameter is supported.");
            }
            else if (!string.IsNullOrWhiteSpace(query.Search))
            {
                var trimmedSearch = query.Search.Trim();
                if (trimmedSearch.Length > ServiceRequestQueryDto.MaxSearchLength)
                {
                    ModelState.AddModelError(
                        "search",
                        $"Search query cannot exceed {ServiceRequestQueryDto.MaxSearchLength} characters.");
                }
                else
                {
                    normalizedSearch = trimmedSearch;
                }
            }
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var isAdmin = User.IsInRole(Roles.Admin);
        var requests = await _service.GetAllAsync(
            userId,
            isAdmin,
            parsedStatus,
            parsedCategoryId,
            normalizedSearch,
            cancellationToken);
        return Ok(requests);
    }

    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ServiceRequestResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceRequestResponseDto>> GetById(
        int id,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = "Authentication is required to view this service request."
            });
        }

        var isAdmin = User.IsInRole(Roles.Admin);
        var result = await _service.GetByIdAsync(id, userId, isAdmin, cancellationToken);

        return result.Status switch
        {
            ServiceResultStatus.Success => Ok(result.Data),
            ServiceResultStatus.NotFound => NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Detail = result.ErrorMessage
            }),
            ServiceResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Detail = result.ErrorMessage
            }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(typeof(ServiceRequestResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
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

    [HttpGet("{id:int}/comments")]
    [ProducesResponseType(typeof(IReadOnlyList<RequestCommentResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<RequestCommentResponseDto>>> GetComments(
        int id,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = "Authentication is required to view comments."
            });
        }

        var isAdmin = User.IsInRole(Roles.Admin);
        var result = await _service.GetCommentsAsync(id, userId, isAdmin, cancellationToken);

        return result.Status switch
        {
            ServiceResultStatus.Success => Ok(result.Data),
            ServiceResultStatus.NotFound => NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Detail = result.ErrorMessage
            }),
            ServiceResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
                Detail = result.ErrorMessage
            }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    [HttpPost("{id:int}/comments")]
    [ProducesResponseType(typeof(RequestCommentResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RequestCommentResponseDto>> AddComment(
        int id,
        [FromBody] CreateRequestCommentDto dto,
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = "Authentication is required to post a comment."
            });
        }

        var isAdmin = User.IsInRole(Roles.Admin);
        var result = await _service.AddCommentAsync(id, dto, userId, isAdmin, cancellationToken);

        return result.Status switch
        {
            ServiceResultStatus.Success => CreatedAtAction(
                nameof(GetComments),
                new { id },
                result.Data),
            ServiceResultStatus.ValidationError => BadRequest(new ValidationProblemDetails(
                new Dictionary<string, string[]>
                {
                    ["content"] = [result.ErrorMessage!]
                })
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "One or more validation errors occurred.",
                Detail = result.ErrorMessage
            }),
            ServiceResultStatus.NotFound => NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Detail = result.ErrorMessage
            }),
            ServiceResultStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Forbidden",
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
