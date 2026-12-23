using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using ServiceRequestTracker.Api.DTOs;
using ServiceRequestTracker.Api.Enums;

namespace ServiceRequestTracker.Tests;

public class ServiceRequestsApiTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _employeeClient;
    private readonly HttpClient _adminClient;
    private readonly int _defaultCategoryId;

    public ServiceRequestsApiTests()
    {
        _factory = new CustomWebApplicationFactory();
        _employeeClient = _factory.CreateClient();
        _adminClient = _factory.CreateClient();

        var employeeToken = RegisterAndGetTokenAsync(_employeeClient, "Alice Employee", "alice@test.local", "Password123").GetAwaiter().GetResult();
        _employeeClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", employeeToken);

        var adminToken = LoginAndGetTokenAsync(_adminClient, CustomWebApplicationFactory.TestAdminEmail, CustomWebApplicationFactory.TestAdminPassword).GetAwaiter().GetResult();
        _adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var categories = _employeeClient.GetFromJsonAsync<List<JsonElement>>("/api/categories").GetAwaiter().GetResult()!;
        _defaultCategoryId = categories.First(c => c.GetProperty("name").GetString() == "Hardware").GetProperty("id").GetInt32();
    }

    public void Dispose()
    {
        _employeeClient.Dispose();
        _adminClient.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task GetAll_WhenDatabaseIsEmpty_ReturnsEmptyArray()
    {
        var response = await _employeeClient.GetAsync("/api/requests");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = await response.Content.ReadFromJsonAsync<List<JsonElement>>();
        Assert.NotNull(items);
        Assert.Empty(items);
    }

    [Fact]
    public async Task Create_ValidRequest_ReturnsCreatedWithLocationOwnerAndOpenStatus()
    {
        var payload = new
        {
            title = "  Laptop not working  ",
            description = "  The laptop is not turning on.  ",
            priority = "High",
            categoryId = _defaultCategoryId,
            createdByUserId = "spoofed-user-id"
        };

        var response = await _employeeClient.PostAsJsonAsync("/api/requests", payload);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("id").GetInt32() > 0);
        Assert.Equal("Laptop not working", body.GetProperty("title").GetString());
        Assert.Equal("The laptop is not turning on.", body.GetProperty("description").GetString());
        Assert.Equal("High", body.GetProperty("priority").GetString());
        Assert.Equal("Open", body.GetProperty("status").GetString());
        Assert.Equal(_defaultCategoryId, body.GetProperty("categoryId").GetInt32());
        Assert.Equal("Hardware", body.GetProperty("categoryName").GetString());
        Assert.NotEqual("spoofed-user-id", body.GetProperty("createdByUserId").GetString());
        Assert.Equal("Alice Employee", body.GetProperty("createdByName").GetString());
        Assert.Equal("alice@test.local", body.GetProperty("createdByEmail").GetString());
        Assert.EndsWith("Z", body.GetProperty("createdAt").GetString());
        Assert.EndsWith("Z", body.GetProperty("updatedAt").GetString());

        Assert.Contains($"/api/requests/{body.GetProperty("id").GetInt32()}", response.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Create_WithClientSuppliedStatusIdAndTimestamps_IgnoresRestrictedFields()
    {
        var fakeTimestamp = "2020-01-01T00:00:00Z";
        var payload = new
        {
            id = 9999,
            title = "VPN access",
            description = "Need access to internal VPN.",
            priority = "Medium",
            categoryId = _defaultCategoryId,
            status = "Resolved",
            createdAt = fakeTimestamp,
            updatedAt = fakeTimestamp
        };

        var response = await _employeeClient.PostAsJsonAsync("/api/requests", payload);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(9999, body.GetProperty("id").GetInt32());
        Assert.Equal("Open", body.GetProperty("status").GetString());
        Assert.NotEqual(fakeTimestamp, body.GetProperty("createdAt").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_MissingOrWhitespaceTitle_ReturnsBadRequest(string? title)
    {
        var payload = new
        {
            title,
            description = "Valid description",
            priority = "Low"
        };

        var response = await _employeeClient.PostAsJsonAsync("/api/requests", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains("Title is required.", problem.Errors.SelectMany(e => e.Value));
    }

    [Fact]
    public async Task Create_TitleExceedingMaxLength_ReturnsBadRequest()
    {
        var payload = new
        {
            title = new string('A', 151),
            description = "Valid description",
            priority = "Low"
        };

        var response = await _employeeClient.PostAsJsonAsync("/api/requests", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \t  ")]
    public async Task Create_MissingOrWhitespaceDescription_ReturnsBadRequest(string? description)
    {
        var payload = new
        {
            title = "Valid title",
            description,
            priority = "Medium"
        };

        var response = await _employeeClient.PostAsJsonAsync("/api/requests", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains("Description is required.", problem.Errors.SelectMany(e => e.Value));
    }

    [Fact]
    public async Task Create_DescriptionExceedingMaxLength_ReturnsBadRequest()
    {
        var payload = new
        {
            title = "Valid title",
            description = new string('B', 2001),
            priority = "High"
        };

        var response = await _employeeClient.PostAsJsonAsync("/api/requests", payload);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("""{"title":"Test","description":"Desc"}""")]
    [InlineData("""{"title":"Test","description":"Desc","priority":null}""")]
    [InlineData("""{"title":"Test","description":"Desc","priority":"Critical"}""")]
    [InlineData("""{"title":"Test","description":"Desc","priority":2}""")]
    [InlineData("""{"title":"Test","description":"Desc","priority":"2"}""")]
    public async Task Create_MissingInvalidOrNumericPriority_ReturnsBadRequest(string json)
    {
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _employeeClient.PostAsync("/api/requests", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(
            problem.Errors.SelectMany(e => e.Value),
            m => m.Contains("Priority must be Low, Medium or High.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Create_MalformedJson_ReturnsBadRequestWithoutStackTrace()
    {
        var content = new StringContent("{ invalid json", Encoding.UTF8, "application/json");
        var response = await _employeeClient.PostAsync("/api/requests", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("at System.", body);
    }

    [Fact]
    public async Task UpdateStatus_ByAdmin_OpenToInProgress_SucceedsAndUpdatesTimestamp()
    {
        var created = await CreateSampleRequestAsync("Monitor flickering", "External monitor blinks.", "Medium");
        await Task.Delay(15);

        var response = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{created.Id}/status",
            new { status = "InProgress" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("InProgress", updated.GetProperty("status").GetString());
        Assert.True(updated.GetProperty("updatedAt").GetDateTime() >= created.UpdatedAt);
    }

    [Fact]
    public async Task UpdateStatus_ByAdmin_InProgressToResolved_Succeeds()
    {
        var created = await CreateSampleRequestAsync("Software install", "Install Visual Studio Code.", "Low");

        var toInProgress = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{created.Id}/status",
            new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.OK, toInProgress.StatusCode);

        var toResolved = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{created.Id}/status",
            new { status = "Resolved" });

        Assert.Equal(HttpStatusCode.OK, toResolved.StatusCode);
        var resolved = await toResolved.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Resolved", resolved.GetProperty("status").GetString());
    }

    [Fact]
    public async Task UpdateStatus_OpenToResolved_ReturnsBadRequestWithMeaningfulMessage()
    {
        var created = await CreateSampleRequestAsync("Keyboard issue", "Spacebar stuck.", "High");

        var response = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{created.Id}/status",
            new { status = "Resolved" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("A request cannot transition directly from Open to Resolved.", problem.Detail);
    }

    [Fact]
    public async Task UpdateStatus_BackwardAndSameStatusTransitions_ReturnBadRequest()
    {
        var created = await CreateSampleRequestAsync("Email access", "Cannot open shared mailbox.", "Medium");

        var openToOpen = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{created.Id}/status",
            new { status = "Open" });
        Assert.Equal(HttpStatusCode.BadRequest, openToOpen.StatusCode);

        var toInProgress = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{created.Id}/status",
            new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.OK, toInProgress.StatusCode);

        var backToOpen = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{created.Id}/status",
            new { status = "Open" });
        Assert.Equal(HttpStatusCode.BadRequest, backToOpen.StatusCode);

        var sameInProgress = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{created.Id}/status",
            new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.BadRequest, sameInProgress.StatusCode);

        var toResolved = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{created.Id}/status",
            new { status = "Resolved" });
        Assert.Equal(HttpStatusCode.OK, toResolved.StatusCode);

        var backToInProgress = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{created.Id}/status",
            new { status = "InProgress" });
        Assert.Equal(HttpStatusCode.BadRequest, backToInProgress.StatusCode);

        var resolvedToOpen = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{created.Id}/status",
            new { status = "Open" });
        Assert.Equal(HttpStatusCode.BadRequest, resolvedToOpen.StatusCode);

        var sameResolved = await _adminClient.PatchAsJsonAsync(
            $"/api/requests/{created.Id}/status",
            new { status = "Resolved" });
        Assert.Equal(HttpStatusCode.BadRequest, sameResolved.StatusCode);
    }

    [Theory]
    [InlineData("""{"status":"Done"}""")]
    [InlineData("""{"status":1}""")]
    [InlineData("""{"status":"1"}""")]
    [InlineData("""{}""")]
    public async Task UpdateStatus_InvalidOrNumericStatus_ReturnsBadRequest(string json)
    {
        var created = await CreateSampleRequestAsync("Printer jam", "Floor 2 printer jammed.", "Low");

        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _adminClient.PatchAsync($"/api/requests/{created.Id}/status", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateStatus_NonexistentRequest_ReturnsNotFound()
    {
        var response = await _adminClient.PatchAsJsonAsync(
            "/api/requests/99999/status",
            new { status = "InProgress" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal("The requested service request was not found.", problem.Detail);
    }

    [Fact]
    public async Task GetById_NonexistentRequest_ReturnsNotFound()
    {
        var response = await _employeeClient.GetAsync("/api/requests/99999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_FilterByStatus_ReturnsOnlyMatchingNewestFirst()
    {
        var first = await CreateSampleRequestAsync("First request", "Still open.", "Low");
        await Task.Delay(10);
        var second = await CreateSampleRequestAsync("Second request", "In progress item.", "Medium");
        await Task.Delay(10);
        var third = await CreateSampleRequestAsync("Third request", "Resolved item.", "High");
        await Task.Delay(10);
        var fourth = await CreateSampleRequestAsync("Fourth request", "Newest open item.", "High");

        await _adminClient.PatchAsJsonAsync($"/api/requests/{second.Id}/status", new { status = "InProgress" });
        await _adminClient.PatchAsJsonAsync($"/api/requests/{third.Id}/status", new { status = "InProgress" });
        await _adminClient.PatchAsJsonAsync($"/api/requests/{third.Id}/status", new { status = "Resolved" });

        var openItems = await _employeeClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?status=Open");
        Assert.NotNull(openItems);
        Assert.Equal(2, openItems.Count);
        Assert.Equal(fourth.Id, openItems[0].GetProperty("id").GetInt32());
        Assert.Equal(first.Id, openItems[1].GetProperty("id").GetInt32());

        var inProgressItems = await _employeeClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?status=InProgress");
        Assert.NotNull(inProgressItems);
        Assert.Single(inProgressItems);
        Assert.Equal(second.Id, inProgressItems[0].GetProperty("id").GetInt32());

        var resolvedItems = await _employeeClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?status=Resolved");
        Assert.NotNull(resolvedItems);
        Assert.Single(resolvedItems);
        Assert.Equal(third.Id, resolvedItems[0].GetProperty("id").GetInt32());

        var caseInsensitive = await _employeeClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?status=inprogress");
        Assert.NotNull(caseInsensitive);
        Assert.Single(caseInsensitive);
    }

    [Theory]
    [InlineData("?status=Invalid")]
    [InlineData("?status=0")]
    [InlineData("?status=1")]
    [InlineData("?status=")]
    [InlineData("?status=Open,Resolved")]
    public async Task GetAll_UnsupportedStatusFilter_ReturnsBadRequest(string queryString)
    {
        var response = await _employeeClient.GetAsync($"/api/requests{queryString}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task<ServiceRequestResponseDto> CreateSampleRequestAsync(
        string title,
        string description,
        string priority)
    {
        var response = await _employeeClient.PostAsJsonAsync("/api/requests", new
        {
            title,
            description,
            priority,
            categoryId = _defaultCategoryId
        });
        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return new ServiceRequestResponseDto
        {
            Id = json.GetProperty("id").GetInt32(),
            Title = json.GetProperty("title").GetString()!,
            Description = json.GetProperty("description").GetString()!,
            Priority = Enum.Parse<RequestPriority>(json.GetProperty("priority").GetString()!),
            Status = Enum.Parse<RequestStatus>(json.GetProperty("status").GetString()!),
            CreatedAt = json.GetProperty("createdAt").GetDateTime(),
            UpdatedAt = json.GetProperty("updatedAt").GetDateTime()
        };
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
