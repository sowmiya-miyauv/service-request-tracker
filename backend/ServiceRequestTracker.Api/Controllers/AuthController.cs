using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ServiceRequestTracker.Api.Constants;
using ServiceRequestTracker.Api.DTOs;
using ServiceRequestTracker.Api.Models;
using ServiceRequestTracker.Api.Services;

namespace ServiceRequestTracker.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json", "application/problem+json")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtTokenService _jwtTokenService;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        IJwtTokenService jwtTokenService)
    {
        _userManager = userManager;
        _jwtTokenService = jwtTokenService;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthResponseDto>> Register([FromBody] RegisterRequestDto dto)
    {
        var fullName = dto.FullName?.Trim();
        var email = dto.Email?.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(fullName))
        {
            ModelState.AddModelError("fullName", "Full name is required.");
            return ValidationProblem(ModelState);
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            ModelState.AddModelError("email", "Email is required.");
            return ValidationProblem(ModelState);
        }

        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            return Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Email already registered.",
                Detail = "An account with this email address already exists."
            });
        }

        var user = new ApplicationUser
        {
            FullName = fullName,
            Email = email,
            UserName = email
        };

        var createResult = await _userManager.CreateAsync(user, dto.Password!);
        if (!createResult.Succeeded)
        {
            foreach (var error in createResult.Errors)
            {
                var key = error.Code.Contains("Password", StringComparison.OrdinalIgnoreCase)
                    ? "password"
                    : error.Code.Contains("Email", StringComparison.OrdinalIgnoreCase) ||
                      error.Code.Contains("UserName", StringComparison.OrdinalIgnoreCase)
                        ? "email"
                        : "registration";

                ModelState.AddModelError(key, error.Description);
            }

            return ValidationProblem(ModelState);
        }

        // Public registration always assigns the Employee role, ignoring any client-supplied role.
        var roleResult = await _userManager.AddToRoleAsync(user, Roles.Employee);
        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);
            return StatusCode(StatusCodes.Status500InternalServerError, new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Registration failed.",
                Detail = "Unable to assign the default employee role."
            });
        }

        var token = _jwtTokenService.CreateToken(user, Roles.Employee);

        var response = new AuthResponseDto
        {
            AccessToken = token.AccessToken,
            ExpiresAt = token.ExpiresAt,
            User = new UserResponseDto
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email!,
                Role = Roles.Employee
            }
        };

        return CreatedAtAction(nameof(Me), response);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginRequestDto dto)
    {
        var email = dto.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email))
        {
            ModelState.AddModelError("email", "Email is required.");
            return ValidationProblem(ModelState);
        }

        var user = await _userManager.FindByEmailAsync(email);
        if (user is null || !await _userManager.CheckPasswordAsync(user, dto.Password!))
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Authentication failed.",
                Detail = "Invalid email or password."
            });
        }

        var roles = await _userManager.GetRolesAsync(user);
        var role = roles.Contains(Roles.Admin) ? Roles.Admin : Roles.Employee;

        var token = _jwtTokenService.CreateToken(user, role);

        return Ok(new AuthResponseDto
        {
            AccessToken = token.AccessToken,
            ExpiresAt = token.ExpiresAt,
            User = new UserResponseDto
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                Role = role
            }
        });
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserResponseDto>> Me()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = "Authentication is required to access this resource."
            });
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return Unauthorized(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Unauthorized",
                Detail = "The authenticated user account no longer exists."
            });
        }

        var roles = await _userManager.GetRolesAsync(user);
        var role = roles.Contains(Roles.Admin) ? Roles.Admin : Roles.Employee;

        return Ok(new UserResponseDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Role = role
        });
    }
}
