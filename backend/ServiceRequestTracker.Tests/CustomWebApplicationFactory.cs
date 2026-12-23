using System.Data.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ServiceRequestTracker.Api.Data;

namespace ServiceRequestTracker.Tests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string TestAdminEmail = "admin@test.local";
    public const string TestAdminPassword = "TestAdminPassword1";
    public const string TestJwtSigningKey = "test-only-signing-key-with-more-than-32-characters-123456";

    private readonly TimeProvider _timeProvider;
    private DbConnection? _connection;

    public CustomWebApplicationFactory()
        : this(TimeProvider.System)
    {
    }

    public CustomWebApplicationFactory(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        // UseSetting populates configuration before top-level Program.cs reads Jwt:SigningKey.
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Server=localhost;Database=unused_in_tests;User=test;Password=test;");
        builder.UseSetting("Jwt:Issuer", "ServiceRequestTracker");
        builder.UseSetting("Jwt:Audience", "ServiceRequestTrackerClient");
        builder.UseSetting("Jwt:SigningKey", TestJwtSigningKey);
        builder.UseSetting("Jwt:ExpirationMinutes", "60");
        builder.UseSetting("SeedAdmin:FullName", "Test Admin");
        builder.UseSetting("SeedAdmin:Email", TestAdminEmail);
        builder.UseSetting("SeedAdmin:Password", TestAdminPassword);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton(_timeProvider);

            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<ApplicationDbContext>();

            // Keep an in-memory SQLite connection open for the lifetime of the test server.
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlite(_connection));

            using var provider = services.BuildServiceProvider();
            using (var scope = provider.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                db.Database.EnsureCreated();
            }

            DatabaseSeeder.SeedAsync(provider).GetAwaiter().GetResult();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _connection?.Dispose();
            _connection = null;
        }
    }
}
