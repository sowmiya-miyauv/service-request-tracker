using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ServiceRequestTracker.Api.Data;

namespace ServiceRequestTracker.Tests;

public class CategoryManagementTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _anonymousClient;
    private readonly HttpClient _employeeClient;
    private readonly HttpClient _adminClient;

    public CategoryManagementTests()
    {
        _factory = new CustomWebApplicationFactory();
        _anonymousClient = _factory.CreateClient();
        _employeeClient = _factory.CreateClient();
        _adminClient = _factory.CreateClient();

        var empToken = RegisterAndGetTokenAsync(_employeeClient, "Cat Employee", "cat.emp@test.local", "Password123")
            .GetAwaiter().GetResult();
        _employeeClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", empToken);

        var adminToken = LoginAndGetTokenAsync(_adminClient, CustomWebApplicationFactory.TestAdminEmail, CustomWebApplicationFactory.TestAdminPassword)
            .GetAwaiter().GetResult();
        _adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
    }

    public void Dispose()
    {
        _anonymousClient.Dispose();
        _employeeClient.Dispose();
        _adminClient.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task DefaultCategories_AreSeededAndIdempotent()
    {
        var expected = new[]
        {
            "Access and Permissions",
            "Email and Communication",
            "Hardware",
            "Network",
            "Other",
            "Software"
        };

        var initial = await _employeeClient.GetFromJsonAsync<List<JsonElement>>("/api/categories");
        Assert.NotNull(initial);
        Assert.Equal(expected, initial.Select(c => c.GetProperty("name").GetString()).OrderBy(x => x).ToArray());

        // Re-running the seeder must not create duplicates.
        await DatabaseSeeder.SeedAsync(_factory.Services);

        var afterReseed = await _adminClient.GetFromJsonAsync<List<JsonElement>>("/api/categories/admin");
        Assert.NotNull(afterReseed);
        Assert.Equal(6, afterReseed.Count);
    }

    [Theory]
    [InlineData("GET", "/api/categories")]
    [InlineData("GET", "/api/categories/admin")]
    [InlineData("GET", "/api/categories/1")]
    [InlineData("POST", "/api/categories")]
    [InlineData("PUT", "/api/categories/1")]
    [InlineData("PATCH", "/api/categories/1/status")]
    public async Task Unauthenticated_CategoryEndpoints_ReturnUnauthorized(string method, string path)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT" or "PATCH")
        {
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        var response = await _anonymousClient.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Employee_CanViewActiveCategories_ButCannotManageCategories()
    {
        var list = await _employeeClient.GetAsync("/api/categories");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);

        var adminList = await _employeeClient.GetAsync("/api/categories/admin");
        Assert.Equal(HttpStatusCode.Forbidden, adminList.StatusCode);

        var getById = await _employeeClient.GetAsync("/api/categories/1");
        Assert.Equal(HttpStatusCode.Forbidden, getById.StatusCode);

        var create = await _employeeClient.PostAsJsonAsync("/api/categories", new { name = "Facilities" });
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);

        var update = await _employeeClient.PutAsJsonAsync("/api/categories/1", new { name = "Renamed" });
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);

        var toggle = await _employeeClient.PatchAsJsonAsync("/api/categories/1/status", new { isActive = false });
        Assert.Equal(HttpStatusCode.Forbidden, toggle.StatusCode);
    }

    [Fact]
    public async Task Admin_CanCreateUpdateDeactivateAndReactivateCategory()
    {
        var create = await _adminClient.PostAsJsonAsync("/api/categories", new
        {
            name = "  Facilities  ",
            description = "  Office AC, lights, desks  "
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.NotNull(create.Headers.Location);

        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetInt32();
        Assert.Equal("Facilities", created.GetProperty("name").GetString());
        Assert.Equal("Office AC, lights, desks", created.GetProperty("description").GetString());
        Assert.True(created.GetProperty("isActive").GetBoolean());

        // Update category
        var update = await _adminClient.PutAsJsonAsync($"/api/categories/{id}", new
        {
            name = "Office Facilities",
            description = "Updated description"
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Office Facilities", updated.GetProperty("name").GetString());
        Assert.Equal("Updated description", updated.GetProperty("description").GetString());

        // Deactivate category
        var deactivate = await _adminClient.PatchAsJsonAsync($"/api/categories/{id}/status", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        Assert.False((await deactivate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("isActive").GetBoolean());

        // Hidden from Employee active list, visible to Admin list.
        var activeList = await _employeeClient.GetFromJsonAsync<List<JsonElement>>("/api/categories");
        Assert.DoesNotContain(activeList!, c => c.GetProperty("id").GetInt32() == id);

        var adminList = await _adminClient.GetFromJsonAsync<List<JsonElement>>("/api/categories/admin");
        Assert.Contains(adminList!, c => c.GetProperty("id").GetInt32() == id && !c.GetProperty("isActive").GetBoolean());

        // Reactivate category
        var reactivate = await _adminClient.PatchAsJsonAsync($"/api/categories/{id}/status", new { isActive = true });
        Assert.Equal(HttpStatusCode.OK, reactivate.StatusCode);
        Assert.True((await reactivate.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("isActive").GetBoolean());

        var activeAfterReactivate = await _employeeClient.GetFromJsonAsync<List<JsonElement>>("/api/categories");
        Assert.Contains(activeAfterReactivate!, c => c.GetProperty("id").GetInt32() == id);
    }

    [Theory]
    [InlineData("hardware")]
    [InlineData("  HARDWARE  ")]
    [InlineData("Hardware")]
    public async Task Admin_CreateDuplicateCategoryName_ReturnsConflict(string duplicateName)
    {
        var response = await _adminClient.PostAsJsonAsync("/api/categories", new { name = duplicateName });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Admin_CreateEmptyCategoryName_ReturnsBadRequest(string? name)
    {
        var response = await _adminClient.PostAsJsonAsync("/api/categories", new { name });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateRequest_RequiresValidActiveCategory()
    {
        // Missing categoryId
        var missing = await _employeeClient.PostAsJsonAsync("/api/requests", new
        {
            title = "No category",
            description = "Should fail.",
            priority = "Low"
        });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);

        // Nonexistent categoryId
        var nonexistent = await _employeeClient.PostAsJsonAsync("/api/requests", new
        {
            title = "Bad category",
            description = "Should fail.",
            priority = "Low",
            categoryId = 99999
        });
        Assert.Equal(HttpStatusCode.BadRequest, nonexistent.StatusCode);

        // Zero categoryId
        var zero = await _employeeClient.PostAsJsonAsync("/api/requests", new
        {
            title = "Zero category",
            description = "Should fail.",
            priority = "Low",
            categoryId = 0
        });
        Assert.Equal(HttpStatusCode.BadRequest, zero.StatusCode);
    }

    [Fact]
    public async Task InactiveCategory_BlocksNewRequests_ButPreservesExistingRequestsAndWorkflow()
    {
        var categories = await _employeeClient.GetFromJsonAsync<List<JsonElement>>("/api/categories");
        var networkId = categories!.First(c => c.GetProperty("name").GetString() == "Network").GetProperty("id").GetInt32();
        var hardwareId = categories!.First(c => c.GetProperty("name").GetString() == "Hardware").GetProperty("id").GetInt32();

        // Create request while Network is active.
        var createdResp = await _employeeClient.PostAsJsonAsync("/api/requests", new
        {
            title = "VPN disconnects",
            description = "Drops every 10 minutes.",
            priority = "High",
            categoryId = networkId
        });
        Assert.Equal(HttpStatusCode.Created, createdResp.StatusCode);
        var requestId = (await createdResp.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        await _employeeClient.PostAsJsonAsync("/api/requests", new
        {
            title = "Keyboard broken",
            description = "Missing enter key.",
            priority = "Low",
            categoryId = hardwareId
        });

        // Deactivate Network.
        var deactivate = await _adminClient.PatchAsJsonAsync($"/api/categories/{networkId}/status", new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);

        // New request using inactive category is rejected.
        var blockedCreate = await _employeeClient.PostAsJsonAsync("/api/requests", new
        {
            title = "Another VPN issue",
            description = "Should fail because category is inactive.",
            priority = "Medium",
            categoryId = networkId
        });
        Assert.Equal(HttpStatusCode.BadRequest, blockedCreate.StatusCode);

        // Existing request keeps its category name and remains accessible.
        var existing = await _employeeClient.GetFromJsonAsync<JsonElement>($"/api/requests/{requestId}");
        Assert.Equal(networkId, existing.GetProperty("categoryId").GetInt32());
        Assert.Equal("Network", existing.GetProperty("categoryName").GetString());

        // Filtering by inactive category still returns the historical request.
        var filteredByCategory = await _employeeClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?categoryId={networkId}&status=Open");
        Assert.NotNull(filteredByCategory);
        Assert.Single(filteredByCategory);
        Assert.Equal(requestId, filteredByCategory[0].GetProperty("id").GetInt32());

        // Invalid category filter returns 400.
        var badFilter = await _employeeClient.GetAsync("/api/requests?categoryId=abc");
        Assert.Equal(HttpStatusCode.BadRequest, badFilter.StatusCode);

        // Status workflow still works cleanly for requests in inactive categories.
        var toInProgress = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{requestId}/status",
            new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.OK, toInProgress.StatusCode);
        Assert.Equal("Network", (await toInProgress.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("categoryName").GetString());

        var filteredInProgress = await _adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?categoryId={networkId}&status=InProgress");
        Assert.NotNull(filteredInProgress);
        Assert.Single(filteredInProgress);

        var toResolved = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{requestId}/status",
            new { status = "Resolved" });
        Assert.Equal(HttpStatusCode.OK, toResolved.StatusCode);
    }

    private static async Task<string> RegisterAndGetTokenAsync(
        HttpClient client,
        string fullName,
        string email,
        string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/register", new { fullName, email, password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }

    private static async Task<string> LoginAndGetTokenAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }
}
