using ServiceRequestTracker.Api.Models;

namespace ServiceRequestTracker.Api.Services;

public record GeneratedToken(string AccessToken, DateTime ExpiresAt);

public interface IJwtTokenService
{
    GeneratedToken CreateToken(ApplicationUser user, string role);
}
