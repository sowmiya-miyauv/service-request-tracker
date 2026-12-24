using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MySqlConnector;
using ServiceRequestTracker.Api.Data;

namespace ServiceRequestTracker.Tests;

[Collection("MySqlIntegration")]
public class MySqlTicketNumberTests
{
    internal static string? ResolveMySqlTestConnectionString()
    {
        var explicitTestConn = Environment.GetEnvironmentVariable("TEST_MYSQL_CONNECTION");
        if (!string.IsNullOrWhiteSpace(explicitTestConn))
        {
            return explicitTestConn;
        }

        var config = new ConfigurationBuilder()
            .AddUserSecrets<Program>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        var defaultConn = config.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(defaultConn) ||
            defaultConn.Contains("YOUR_DB_USER", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var builder = new MySqlConnectionStringBuilder(defaultConn)
        {
            Database = "service_request_tracker_test"
        };
        return builder.ConnectionString;
    }

    internal static async Task ResetTestDatabaseAsync(string connectionString, string? targetMigration = null)
    {
        var builder = new MySqlConnectionStringBuilder(connectionString);
        var dbName = builder.Database;
        builder.Database = "";

        await using (var conn = new MySqlConnection(builder.ConnectionString))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"DROP DATABASE IF EXISTS `{dbName}`; CREATE DATABASE `{dbName}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;";
            await cmd.ExecuteNonQueryAsync();
        }

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 0)))
            .Options;

        await using var db = new ApplicationDbContext(options);
        if (string.IsNullOrWhiteSpace(targetMigration))
        {
            await db.Database.MigrateAsync();
        }
        else
        {
            var migrator = db.Database.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>();
            await migrator.MigrateAsync(targetMigration);
        }
    }

    [Fact]
    public async Task MySql_ConcurrentRequestCreation_GeneratesUniqueSequentialTicketsWithoutDuplicates()
    {
        var connectionString = ResolveMySqlTestConnectionString();
        Assert.False(
            string.IsNullOrWhiteSpace(connectionString),
            "MySQL test connection string is required to verify real MySQL locking behavior.");

        await ResetTestDatabaseAsync(connectionString!);

        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 9, 15, 14, 0, 0, TimeSpan.Zero));
        await using var factory = new MySqlWebApplicationFactory(connectionString!, clock);

        using var setupClient = factory.CreateClient();
        var regResp = await setupClient.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Concurrency User",
            email = "concurrent@test.local",
            password = "Password123"
        });
        regResp.EnsureSuccessStatusCode();
        var token = (await regResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;

        setupClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var categories = await setupClient.GetFromJsonAsync<List<JsonElement>>("/api/categories");
        var hardwareId = categories!.First(c => c.GetProperty("name").GetString() == "Hardware").GetProperty("id").GetInt32();

        // Fire 20 concurrent POST /api/requests calls simultaneously to exercise InnoDB locks & transactions.
        const int concurrentCount = 20;
        var tickets = new ConcurrentBag<string>();

        await Task.WhenAll(Enumerable.Range(1, concurrentCount).Select(async index =>
        {
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var resp = await client.PostAsJsonAsync("/api/requests", new
            {
                title = $"Concurrent request {index}",
                description = "Testing MySQL atomic sequence allocation.",
                priority = "High",
                categoryId = hardwareId
            });
            Assert.Equal(HttpStatusCode.Created, resp.StatusCode);

            var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
            tickets.Add(body.GetProperty("ticketNumber").GetString()!);
        }));

        var distinct = tickets.Distinct().OrderBy(t => t).ToList();
        Assert.Equal(concurrentCount, distinct.Count);

        var expected = Enumerable.Range(1, concurrentCount)
            .Select(i => $"SR-2026-{i:D4}")
            .ToList();
        Assert.Equal(expected, distinct);
    }

    [Fact]
    public async Task MySql_RestartPersistence_RetainsTicketsAndContinuesSequenceWithoutReuse()
    {
        var connectionString = ResolveMySqlTestConnectionString();
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        await ResetTestDatabaseAsync(connectionString!);

        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero));
        string token;
        int hardwareId;
        int firstId;

        // First application lifecycle
        await using (var factory1 = new MySqlWebApplicationFactory(connectionString!, clock))
        {
            using var client1 = factory1.CreateClient();
            var reg = await client1.PostAsJsonAsync("/api/auth/register", new
            {
                fullName = "Restart User",
                email = "restart@test.local",
                password = "Password123"
            });
            reg.EnsureSuccessStatusCode();
            token = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;

            client1.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var cats = await client1.GetFromJsonAsync<List<JsonElement>>("/api/categories");
            hardwareId = cats!.First(c => c.GetProperty("name").GetString() == "Hardware").GetProperty("id").GetInt32();

            var r1 = await client1.PostAsJsonAsync("/api/requests", new { title = "Req 1", description = "Desc 1", priority = "Low", categoryId = hardwareId });
            var r2 = await client1.PostAsJsonAsync("/api/requests", new { title = "Req 2", description = "Desc 2", priority = "Medium", categoryId = hardwareId });
            r1.EnsureSuccessStatusCode();
            r2.EnsureSuccessStatusCode();

            var body1 = await r1.Content.ReadFromJsonAsync<JsonElement>();
            var body2 = await r2.Content.ReadFromJsonAsync<JsonElement>();
            firstId = body1.GetProperty("id").GetInt32();
            Assert.Equal("SR-2026-0001", body1.GetProperty("ticketNumber").GetString());
            Assert.Equal("SR-2026-0002", body2.GetProperty("ticketNumber").GetString());
        }

        // Simulated application restart with a fresh WebApplicationFactory
        await using (var factory2 = new MySqlWebApplicationFactory(connectionString!, clock))
        {
            using var client2 = factory2.CreateClient();
            client2.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var persisted = await client2.GetFromJsonAsync<JsonElement>($"/api/requests/{firstId}");
            Assert.Equal("SR-2026-0001", persisted.GetProperty("ticketNumber").GetString());

            var r3 = await client2.PostAsJsonAsync("/api/requests", new { title = "Req 3", description = "Desc 3", priority = "High", categoryId = hardwareId });
            r3.EnsureSuccessStatusCode();
            var body3 = await r3.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("SR-2026-0003", body3.GetProperty("ticketNumber").GetString());
        }
    }

    [Fact]
    public async Task MySql_MigrationBackfill_AssignsChronologicalTicketsAndInitializesSequences()
    {
        var connectionString = ResolveMySqlTestConnectionString();
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        // 1. Migrate only up to the pre-ticket-number schema.
        await ResetTestDatabaseAsync(connectionString!, "20261223055048_AddRequestCategories");

        // 2. Insert pre-existing rows across 2025 and 2026, including identical CreatedAt timestamps.
        await using (var conn = new MySqlConnection(connectionString))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO `service_requests` (`Title`, `Description`, `Priority`, `Status`, `CreatedAt`, `UpdatedAt`, `CategoryId`) VALUES
                ('Legacy 2025 A', 'Oldest 2025', 'Low', 'Resolved', '2025-11-10 08:00:00.000000', '2025-11-10 08:00:00.000000', 6),
                ('Legacy 2025 B', 'Same timestamp as A', 'Medium', 'Resolved', '2025-11-10 08:00:00.000000', '2025-11-10 08:00:00.000000', 6),
                ('Legacy 2026 A', 'First 2026', 'High', 'Open', '2026-01-05 10:00:00.000000', '2026-01-05 10:00:00.000000', 1),
                ('Legacy 2026 B', 'Second 2026', 'Low', 'InProgress', '2026-02-15 12:00:00.000000', '2026-02-15 12:00:00.000000', 2);
            ";
            await cmd.ExecuteNonQueryAsync();
        }

        // 3. Apply the ticket number migration.
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 0)))
            .Options;

        await using (var db = new ApplicationDbContext(options))
        {
            await db.Database.MigrateAsync();

            var rows = await db.ServiceRequests
                .OrderBy(r => r.CreatedAt)
                .ThenBy(r => r.Id)
                .Select(r => new { r.Title, r.TicketNumber })
                .ToListAsync();

            Assert.Equal("SR-2025-0001", rows[0].TicketNumber);
            Assert.Equal("Legacy 2025 A", rows[0].Title);
            Assert.Equal("SR-2025-0002", rows[1].TicketNumber);
            Assert.Equal("Legacy 2025 B", rows[1].Title);
            Assert.Equal("SR-2026-0001", rows[2].TicketNumber);
            Assert.Equal("Legacy 2026 A", rows[2].Title);
            Assert.Equal("SR-2026-0002", rows[3].TicketNumber);
            Assert.Equal("Legacy 2026 B", rows[3].Title);

            var seq2025 = await db.TicketSequences.FindAsync(2025);
            var seq2026 = await db.TicketSequences.FindAsync(2026);
            Assert.Equal(2, seq2025!.LastNumber);
            Assert.Equal(2, seq2026!.LastNumber);
        }

        // 4. Verify the next newly created 2026 request receives SR-2026-0003.
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));
        await using var factory = new MySqlWebApplicationFactory(connectionString!, clock);
        using var client = factory.CreateClient();
        var reg = await client.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Post Migration User",
            email = "postmig@test.local",
            password = "Password123"
        });
        reg.EnsureSuccessStatusCode();
        var token = (await reg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var createdResp = await client.PostAsJsonAsync("/api/requests", new
        {
            title = "Post migration req",
            description = "Continues from 2026 sequence 2.",
            priority = "High",
            categoryId = 1
        });
        createdResp.EnsureSuccessStatusCode();
        var created = await createdResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("SR-2026-0003", created.GetProperty("ticketNumber").GetString());
    }

    internal sealed class MySqlWebApplicationFactory : WebApplicationFactory<Program>
    {
        private readonly string _connectionString;
        private readonly TimeProvider _timeProvider;

        public MySqlWebApplicationFactory(string connectionString, TimeProvider timeProvider)
        {
            _connectionString = connectionString;
            _timeProvider = timeProvider;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");

            builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
            builder.UseSetting("Jwt:Issuer", "ServiceRequestTracker");
            builder.UseSetting("Jwt:Audience", "ServiceRequestTrackerClient");
            builder.UseSetting("Jwt:SigningKey", CustomWebApplicationFactory.TestJwtSigningKey);
            builder.UseSetting("Jwt:ExpirationMinutes", "60");
            builder.UseSetting("SeedAdmin:FullName", "Test Admin");
            builder.UseSetting("SeedAdmin:Email", CustomWebApplicationFactory.TestAdminEmail);
            builder.UseSetting("SeedAdmin:Password", CustomWebApplicationFactory.TestAdminPassword);

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(_timeProvider);

                using var provider = services.BuildServiceProvider();
                DatabaseSeeder.SeedAsync(provider).GetAwaiter().GetResult();
            });
        }
    }
}
