using Microsoft.AspNetCore.Identity;

namespace ServiceRequestTracker.Api.Models;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
}
