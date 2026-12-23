using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ServiceRequestTracker.Api.Data;
using ServiceRequestTracker.Api.Models;
using ServiceRequestTracker.Api.Services;

namespace ServiceRequestTracker.Tests;

public sealed class MutableTimeProvider : TimeProvider
{
    private DateTimeOffset _utcNow;

    public MutableTimeProvider(DateTimeOffset initialUtcNow)
    {
        _utcNow = initialUtcNow.ToUniversalTime();
    }

    public void SetUtcNow(DateTimeOffset utcNow) => _utcNow = utcNow.ToUniversalTime();

    public void AdvanceSeconds(double seconds) => _utcNow = _utcNow.AddSeconds(seconds);

    public override DateTimeOffset GetUtcNow() => _utcNow;
}

public class TicketNumberTests
{
    [Fact]
    public async Task CreateMultipleRequests_GeneratesSequentialTicketNumbersInExpectedFormat()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero));
        using var factory = new CustomWebApplicationFactory(clock);
        using var client = await CreateEmployeeClientAsync(factory, "seq.emp@test.local");
        var categoryId = await GetHardwareCategoryIdAsync(client);

        var first = await CreateRequestAsync(client, "First issue", "Desc 1", "Low", categoryId);
        clock.AdvanceSeconds(5);
        var second = await CreateRequestAsync(client, "Second issue", "Desc 2", "Medium", categoryId);
        clock.AdvanceSeconds(5);
        var third = await CreateRequestAsync(client, "Third issue", "Desc 3", "High", categoryId);

        Assert.Matches(@"^SR-2026-0001$", first.GetProperty("ticketNumber").GetString()!);
        Assert.Equal("SR-2026-0002", second.GetProperty("ticketNumber").GetString());
        Assert.Equal("SR-2026-0003", third.GetProperty("ticketNumber").GetString());
    }

    [Fact]
    public async Task CreateRequest_IgnoresClientSuppliedTicketNumber()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 3, 1, 9, 0, 0, TimeSpan.Zero));
        using var factory = new CustomWebApplicationFactory(clock);
        using var client = await CreateEmployeeClientAsync(factory, "spoof.emp@test.local");
        var categoryId = await GetHardwareCategoryIdAsync(client);

        var response = await client.PostAsJsonAsync("/api/requests", new
        {
            title = "Spoof attempt",
            description = "Client tries to pick ticket number.",
            priority = "Medium",
            categoryId,
            ticketNumber = "SR-1999-9999"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("SR-2026-0001", body.GetProperty("ticketNumber").GetString());
    }

    [Fact]
    public async Task NewCalendarYear_ResetsSequenceTo0001_AndPreservesPreviousYear()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 31, 23, 59, 50, TimeSpan.Zero));
        using var factory = new CustomWebApplicationFactory(clock);
        using var client = await CreateEmployeeClientAsync(factory, "year.emp@test.local");
        var categoryId = await GetHardwareCategoryIdAsync(client);

        var dec1 = await CreateRequestAsync(client, "Year end 1", "Desc", "Low", categoryId);
        var dec2 = await CreateRequestAsync(client, "Year end 2", "Desc", "Low", categoryId);

        // Cross UTC midnight into 2027.
        clock.SetUtcNow(new DateTimeOffset(2027, 1, 1, 0, 0, 5, TimeSpan.Zero));
        var jan1 = await CreateRequestAsync(client, "New year 1", "Desc", "High", categoryId);
        var jan2 = await CreateRequestAsync(client, "New year 2", "Desc", "High", categoryId);

        Assert.Equal("SR-2026-0001", dec1.GetProperty("ticketNumber").GetString());
        Assert.Equal("SR-2026-0002", dec2.GetProperty("ticketNumber").GetString());
        Assert.Equal("SR-2027-0001", jan1.GetProperty("ticketNumber").GetString());
        Assert.Equal("SR-2027-0002", jan2.GetProperty("ticketNumber").GetString());
    }

    [Fact]
    public async Task SequenceGreaterThan9999_FormatsWithoutTruncation()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 8, 10, 12, 0, 0, TimeSpan.Zero));
        using var factory = new CustomWebApplicationFactory(clock);
        using var client = await CreateEmployeeClientAsync(factory, "large.emp@test.local");
        var categoryId = await GetHardwareCategoryIdAsync(client);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.TicketSequences.Add(new TicketSequence { Year = 2026, LastNumber = 9999 });
            await db.SaveChangesAsync();
        }

        var tenthThousand = await CreateRequestAsync(client, "Ticket 10000", "High volume", "Medium", categoryId);
        var tenthThousandOne = await CreateRequestAsync(client, "Ticket 10001", "High volume", "Medium", categoryId);

        Assert.Equal("SR-2026-10000", tenthThousand.GetProperty("ticketNumber").GetString());
        Assert.Equal("SR-2026-10001", tenthThousandOne.GetProperty("ticketNumber").GetString());
        Assert.Matches(@"^SR-\d{4}-\d{4,}$", tenthThousand.GetProperty("ticketNumber").GetString()!);
    }

    [Fact]
    public async Task StatusTransitions_DoNotChangeTicketNumber()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 5, 1, 8, 0, 0, TimeSpan.Zero));
        using var factory = new CustomWebApplicationFactory(clock);
        using var empClient = await CreateEmployeeClientAsync(factory, "immutable.emp@test.local");
        using var adminClient = await CreateAdminClientAsync(factory);
        var categoryId = await GetHardwareCategoryIdAsync(empClient);

        var created = await CreateRequestAsync(empClient, "Immutable ticket", "Desc", "High", categoryId);
        var id = created.GetProperty("id").GetInt32();
        var originalTicket = created.GetProperty("ticketNumber").GetString();

        var inProgressResp = await adminClient.PatchAsJsonAsync($"/api/requests/{id}/status", new { status = "InProgress" });
        inProgressResp.EnsureSuccessStatusCode();
        var inProgress = await inProgressResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(originalTicket, inProgress.GetProperty("ticketNumber").GetString());

        var resolvedResp = await adminClient.PatchAsJsonAsync($"/api/requests/{id}/status", new { status = "Resolved" });
        resolvedResp.EnsureSuccessStatusCode();
        var resolved = await resolvedResp.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(originalTicket, resolved.GetProperty("ticketNumber").GetString());
    }

    [Fact]
    public async Task SearchByTicketNumber_SupportsExactPartialCaseInsensitiveAndEnforcesOwnership()
    {
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.Zero));
        using var factory = new CustomWebApplicationFactory(clock);
        using var aliceClient = await CreateEmployeeClientAsync(factory, "alice.search@test.local");
        using var bobClient = await CreateEmployeeClientAsync(factory, "bob.search@test.local");
        using var adminClient = await CreateAdminClientAsync(factory);
        var categoryId = await GetHardwareCategoryIdAsync(aliceClient);

        var alice1 = await CreateRequestAsync(aliceClient, "Alice One", "Desc", "Low", categoryId);
        clock.AdvanceSeconds(2);
        var bob1 = await CreateRequestAsync(bobClient, "Bob One", "Desc", "High", categoryId);
        clock.AdvanceSeconds(2);

        clock.SetUtcNow(new DateTimeOffset(2027, 1, 2, 10, 0, 0, TimeSpan.Zero));
        var alice2 = await CreateRequestAsync(aliceClient, "Alice 2027", "Desc", "Medium", categoryId);

        var alice1Ticket = alice1.GetProperty("ticketNumber").GetString()!; // SR-2026-0001
        var bob1Ticket = bob1.GetProperty("ticketNumber").GetString()!;     // SR-2026-0002
        var alice2Ticket = alice2.GetProperty("ticketNumber").GetString()!; // SR-2027-0001

        // Exact case-insensitive search for Alice's ticket
        var aliceExact = await aliceClient.GetFromJsonAsync<List<JsonElement>>($"/api/requests?search={alice1Ticket.ToLowerInvariant()}");
        Assert.Single(aliceExact!);
        Assert.Equal(alice1Ticket, aliceExact![0].GetProperty("ticketNumber").GetString());

        // Partial search across years for Alice excludes Bob's SR-2026-0002
        var alicePartial2026 = await aliceClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=sr-2026");
        Assert.Single(alicePartial2026!);
        Assert.Equal(alice1Ticket, alicePartial2026![0].GetProperty("ticketNumber").GetString());

        // Alice searching specifically for Bob's ticket gets empty list
        var aliceSearchesBob = await aliceClient.GetFromJsonAsync<List<JsonElement>>($"/api/requests?search={bob1Ticket}");
        Assert.Empty(aliceSearchesBob!);

        // Admin searching partial SR-2026 sees both Alice's and Bob's 2026 tickets
        var adminPartial2026 = await adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=SR-2026");
        Assert.Equal(2, adminPartial2026!.Count);

        // Combined search + status + categoryId filter
        var combined = await adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search=2027&status=Open&categoryId={categoryId}");
        Assert.Single(combined!);
        Assert.Equal(alice2Ticket, combined![0].GetProperty("ticketNumber").GetString());
    }

    private static async Task<HttpClient> CreateEmployeeClientAsync(CustomWebApplicationFactory factory, string email)
    {
        var client = factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Employee User",
            email,
            password = "Password123"
        });
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString()!);
        return client;
    }

    private static async Task<HttpClient> CreateAdminClientAsync(CustomWebApplicationFactory factory)
    {
        var client = factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = CustomWebApplicationFactory.TestAdminEmail,
            password = CustomWebApplicationFactory.TestAdminPassword
        });
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString()!);
        return client;
    }

    private static async Task<int> GetHardwareCategoryIdAsync(HttpClient client)
    {
        var categories = await client.GetFromJsonAsync<List<JsonElement>>("/api/categories");
        return categories!.First(c => c.GetProperty("name").GetString() == "Hardware").GetProperty("id").GetInt32();
    }

    private static async Task<JsonElement> CreateRequestAsync(
        HttpClient client,
        string title,
        string description,
        string priority,
        int categoryId)
    {
        var resp = await client.PostAsJsonAsync("/api/requests", new
        {
            title,
            description,
            priority,
            categoryId
        });
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<JsonElement>();
    }
}
