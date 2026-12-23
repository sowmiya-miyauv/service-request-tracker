using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace ServiceRequestTracker.Tests;

public class AuthAndAuthorizationTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _anonymousClient;

    public AuthAndAuthorizationTests()
    {
        _factory = new CustomWebApplicationFactory();
        _anonymousClient = _factory.CreateClient();
    }

    public void Dispose()
    {
        _anonymousClient.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Register_ValidEmployee_AlwaysAssignsEmployeeRoleEvenIfAdminRequested()
    {
        var response = await _anonymousClient.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Bob Smith",
            email = "bob@test.local",
            password = "Password123",
            role = "Admin"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Employee", body.GetProperty("user").GetProperty("role").GetString());
        Assert.Equal("Bob Smith", body.GetProperty("user").GetProperty("fullName").GetString());

        var token = body.GetProperty("accessToken").GetString()!;
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Equal("Employee", jwt.Claims.First(c => c.Type == ClaimTypes.Role).Value);
        Assert.Equal(body.GetProperty("user").GetProperty("id").GetString(), jwt.Claims.First(c => c.Type == ClaimTypes.NameIdentifier).Value);
    }

    [Fact]
    public async Task Register_DuplicateEmail_ReturnsConflict()
    {
        var first = await _anonymousClient.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "First User",
            email = "dup@test.local",
            password = "Password123"
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await _anonymousClient.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Second User",
            email = "DUP@test.local",
            password = "Password123"
        });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Login_AndMe_WorkForEmployeeAndSeededAdmin()
    {
        await RegisterAsync("Jane Doe", "jane@test.local", "Password123");

        var employeeLogin = await _anonymousClient.PostAsJsonAsync("/api/auth/login", new
        {
            email = "jane@test.local",
            password = "Password123"
        });
        Assert.Equal(HttpStatusCode.OK, employeeLogin.StatusCode);
        var employeeBody = await employeeLogin.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Employee", employeeBody.GetProperty("user").GetProperty("role").GetString());

        using var employeeClient = CreateAuthenticatedClient(employeeBody.GetProperty("accessToken").GetString()!);
        var employeeMe = await employeeClient.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.Equal("Jane Doe", employeeMe.GetProperty("fullName").GetString());
        Assert.Equal("Employee", employeeMe.GetProperty("role").GetString());

        var adminLogin = await _anonymousClient.PostAsJsonAsync("/api/auth/login", new
        {
            email = CustomWebApplicationFactory.TestAdminEmail,
            password = CustomWebApplicationFactory.TestAdminPassword
        });
        Assert.Equal(HttpStatusCode.OK, adminLogin.StatusCode);
        var adminBody = await adminLogin.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Admin", adminBody.GetProperty("user").GetProperty("role").GetString());

        using var adminClient = CreateAuthenticatedClient(adminBody.GetProperty("accessToken").GetString()!);
        var adminMe = await adminClient.GetFromJsonAsync<JsonElement>("/api/auth/me");
        Assert.Equal("Admin", adminMe.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Login_InvalidPassword_ReturnsUnauthorized()
    {
        await RegisterAsync("John Doe", "john@test.local", "Password123");

        var response = await _anonymousClient.PostAsJsonAsync("/api/auth/login", new
        {
            email = "john@test.local",
            password = "WrongPassword1"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/auth/me")]
    [InlineData("GET", "/api/requests")]
    [InlineData("GET", "/api/requests/1")]
    [InlineData("POST", "/api/requests")]
    [InlineData("PATCH", "/api/requests/1/status")]
    public async Task UnauthenticatedRequests_ReturnUnauthorized(string method, string path)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PATCH")
        {
            request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        var response = await _anonymousClient.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ExpiredToken_ReturnsUnauthorizedWithSessionExpiredMessage()
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(CustomWebApplicationFactory.TestJwtSigningKey));
        var expiredToken = new JwtSecurityToken(
            issuer: "ServiceRequestTracker",
            audience: "ServiceRequestTrackerClient",
            claims: [new Claim(ClaimTypes.NameIdentifier, "expired-user"), new Claim(ClaimTypes.Role, "Employee")],
            notBefore: DateTime.UtcNow.AddHours(-2),
            expires: DateTime.UtcNow.AddMinutes(-30),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        var encoded = new JwtSecurityTokenHandler().WriteToken(expiredToken);
        using var client = CreateAuthenticatedClient(encoded);

        var response = await client.GetAsync("/api/requests");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("expired", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Employee_CannotAccessAnotherEmployeesRequest_OrUpdateStatus()
    {
        var aliceToken = await RegisterAsync("Alice One", "alice1@test.local", "Password123");
        var bobToken = await RegisterAsync("Bob Two", "bob2@test.local", "Password123");

        using var aliceClient = CreateAuthenticatedClient(aliceToken);
        using var bobClient = CreateAuthenticatedClient(bobToken);

        var categories = await aliceClient.GetFromJsonAsync<List<JsonElement>>("/api/categories");
        var hardwareId = categories!.First(c => c.GetProperty("name").GetString() == "Hardware").GetProperty("id").GetInt32();

        var createResponse = await aliceClient.PostAsJsonAsync("/api/requests", new
        {
            title = "Alice Laptop",
            description = "Battery drains quickly.",
            priority = "High",
            categoryId = hardwareId
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>();
        var requestId = created.GetProperty("id").GetInt32();

        // Bob's list does not include Alice's request.
        var bobList = await bobClient.GetFromJsonAsync<List<JsonElement>>("/api/requests");
        Assert.NotNull(bobList);
        Assert.Empty(bobList);

        // Bob cannot view Alice's request directly.
        var bobGetById = await bobClient.GetAsync($"/api/requests/{requestId}");
        Assert.Equal(HttpStatusCode.Forbidden, bobGetById.StatusCode);

        // Neither Alice nor Bob can update status.
        var alicePatch = await aliceClient.PatchAsJsonAsync($"/api/requests/{requestId}/status", new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.Forbidden, alicePatch.StatusCode);

        var bobPatch = await bobClient.PatchAsJsonAsync($"/api/requests/{requestId}/status", new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.Forbidden, bobPatch.StatusCode);
    }

    [Fact]
    public async Task Admin_CanViewAllEmployeeRequests_UpdateStatuses_AndCannotCreateRequests()
    {
        var aliceToken = await RegisterAsync("Alice Owner", "alice.owner@test.local", "Password123");
        var bobToken = await RegisterAsync("Bob Owner", "bob.owner@test.local", "Password123");
        var adminToken = await LoginAsync(CustomWebApplicationFactory.TestAdminEmail, CustomWebApplicationFactory.TestAdminPassword);

        using var aliceClient = CreateAuthenticatedClient(aliceToken);
        using var bobClient = CreateAuthenticatedClient(bobToken);
        using var adminClient = CreateAuthenticatedClient(adminToken);

        var categories = await aliceClient.GetFromJsonAsync<List<JsonElement>>("/api/categories");
        var hardwareId = categories!.First(c => c.GetProperty("name").GetString() == "Hardware").GetProperty("id").GetInt32();
        var networkId = categories!.First(c => c.GetProperty("name").GetString() == "Network").GetProperty("id").GetInt32();

        var aliceReq = await aliceClient.PostAsJsonAsync("/api/requests", new
        {
            title = "Alice Ticket",
            description = "VPN issue.",
            priority = "Medium",
            categoryId = networkId
        });
        var aliceId = (await aliceReq.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        await bobClient.PostAsJsonAsync("/api/requests", new
        {
            title = "Bob Ticket",
            description = "Monitor issue.",
            priority = "Low",
            categoryId = hardwareId
        });

        var adminList = await adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests");
        Assert.NotNull(adminList);
        Assert.Equal(2, adminList.Count);
        Assert.Contains(adminList, r => r.GetProperty("createdByName").GetString() == "Alice Owner");
        Assert.Contains(adminList, r => r.GetProperty("createdByName").GetString() == "Bob Owner");

        // Admin cannot create employee requests.
        var adminCreate = await adminClient.PostAsJsonAsync("/api/requests", new
        {
            title = "Admin Ticket",
            description = "Should be forbidden.",
            priority = "Low",
            categoryId = hardwareId
        });
        Assert.Equal(HttpStatusCode.Forbidden, adminCreate.StatusCode);

        // Admin transitions Alice's request through Open -> InProgress -> Resolved.
        var toInProgress = await adminClient.PatchAsJsonAsync($"/api/requests/{aliceId}/status", new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.OK, toInProgress.StatusCode);

        var toResolved = await adminClient.PatchAsJsonAsync($"/api/requests/{aliceId}/status", new { status = "Resolved" });
        Assert.Equal(HttpStatusCode.OK, toResolved.StatusCode);
    }

    private HttpClient CreateAuthenticatedClient(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<string> RegisterAsync(string fullName, string email, string password)
    {
        var response = await _anonymousClient.PostAsJsonAsync("/api/auth/register", new { fullName, email, password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var response = await _anonymousClient.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }
}
