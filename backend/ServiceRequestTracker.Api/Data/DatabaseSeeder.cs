using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ServiceRequestTracker.Api.Constants;
using ServiceRequestTracker.Api.Models;
using ServiceRequestTracker.Api.Options;

namespace ServiceRequestTracker.Api.Data;

public static class DatabaseSeeder
{
    public static readonly (string Name, string Description)[] DefaultCategories =
    [
        ("Hardware", "Laptop, monitor, keyboard, mouse, and other hardware issues."),
        ("Software", "Application installations, licenses, crashes, and software updates."),
        ("Network", "Wi-Fi connectivity, VPN access, and office network issues."),
        ("Access and Permissions", "System access requests, folder permissions, and account privileges."),
        ("Email and Communication", "Email client setup, shared mailboxes, and collaboration tools."),
        ("Other", "General internal service requests that do not fit other categories.")
    ];

    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var seedAdmin = scope.ServiceProvider.GetRequiredService<IOptions<SeedAdminOptions>>().Value;
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DatabaseSeeder");

        await SeedRolesAsync(roleManager);
        await SeedCategoriesAsync(dbContext, logger);
        await SeedAdminUserAsync(userManager, seedAdmin, logger);
    }

    private static async Task SeedRolesAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var role in new[] { Roles.Admin, Roles.Employee })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var roleResult = await roleManager.CreateAsync(new IdentityRole(role));
                if (!roleResult.Succeeded)
                {
                    var errors = string.Join("; ", roleResult.Errors.Select(e => e.Description));
                    throw new InvalidOperationException($"Failed to seed role '{role}': {errors}");
                }
            }
        }
    }

    private static async Task SeedCategoriesAsync(ApplicationDbContext dbContext, ILogger logger)
    {
        var existingNames = (await dbContext.RequestCategories
                .AsNoTracking()
                .Select(c => c.Name)
                .ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var now = DateTime.UtcNow;
        var addedCount = 0;

        foreach (var (name, description) in DefaultCategories)
        {
            if (existingNames.Contains(name))
            {
                continue;
            }

            dbContext.RequestCategories.Add(new RequestCategory
            {
                Name = name,
                Description = description,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            });
            addedCount++;
        }

        if (addedCount > 0)
        {
            await dbContext.SaveChangesAsync();
            logger.LogInformation("Seeded {Count} default request categories.", addedCount);
        }
    }

    private static async Task SeedAdminUserAsync(
        UserManager<ApplicationUser> userManager,
        SeedAdminOptions seedAdmin,
        ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(seedAdmin.Email) || string.IsNullOrWhiteSpace(seedAdmin.Password))
        {
            logger.LogWarning(
                "SeedAdmin:Email or SeedAdmin:Password is not configured; skipping initial Admin account creation. " +
                "Configure them via dotnet user-secrets or environment variables.");
            return;
        }

        var normalizedEmail = seedAdmin.Email.Trim();
        var existingAdmin = await userManager.FindByEmailAsync(normalizedEmail);

        if (existingAdmin is null)
        {
            var adminUser = new ApplicationUser
            {
                UserName = normalizedEmail,
                Email = normalizedEmail,
                FullName = string.IsNullOrWhiteSpace(seedAdmin.FullName)
                    ? "System Administrator"
                    : seedAdmin.FullName.Trim(),
                EmailConfirmed = true
            };

            var createResult = await userManager.CreateAsync(adminUser, seedAdmin.Password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to seed initial Admin account: {errors}");
            }

            existingAdmin = adminUser;
            logger.LogInformation("Seeded initial Admin account ({Email}).", normalizedEmail);
        }

        if (!await userManager.IsInRoleAsync(existingAdmin, Roles.Admin))
        {
            var addRoleResult = await userManager.AddToRoleAsync(existingAdmin, Roles.Admin);
            if (!addRoleResult.Succeeded)
            {
                var errors = string.Join("; ", addRoleResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to assign Admin role to seeded user: {errors}");
            }
        }
    }
}
