using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace ServiceRequestTracker.Tests;

public class RequestCommentsTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly MutableTimeProvider _clock;
    private readonly HttpClient _anonymousClient;
    private readonly HttpClient _aliceClient;
    private readonly HttpClient _bobClient;
    private readonly HttpClient _adminClient;
    private readonly int _aliceRequestId;

    public RequestCommentsTests()
    {
        _clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 28, 9, 0, 0, TimeSpan.Zero));
        _factory = new CustomWebApplicationFactory(_clock);
        _anonymousClient = _factory.CreateClient();

        _aliceClient = RegisterEmployeeAsync("Alice Johnson", "alice.comments@example.com").GetAwaiter().GetResult();
        _bobClient = RegisterEmployeeAsync("Bob Patel", "bob.comments@example.com").GetAwaiter().GetResult();
        _adminClient = LoginAdminAsync().GetAwaiter().GetResult();

        var categories = _aliceClient.GetFromJsonAsync<List<JsonElement>>("/api/categories").GetAwaiter().GetResult()!;
        var hardwareId = categories.First(c => c.GetProperty("name").GetString() == "Hardware").GetProperty("id").GetInt32();

        var created = CreateRequestAsync(_aliceClient, "Keyboard key stuck", "Spacebar sticks intermittently.", "Medium", hardwareId)
            .GetAwaiter().GetResult();
        _aliceRequestId = created.GetProperty("id").GetInt32();
    }

    public void Dispose()
    {
        _anonymousClient.Dispose();
        _aliceClient.Dispose();
        _bobClient.Dispose();
        _adminClient.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Comments_Unauthenticated_ReturnsUnauthorized()
    {
        var getResp = await _anonymousClient.GetAsync($"/api/requests/{_aliceRequestId}/comments");
        Assert.Equal(HttpStatusCode.Unauthorized, getResp.StatusCode);

        var postResp = await _anonymousClient.PostAsJsonAsync(
            $"/api/requests/{_aliceRequestId}/comments",
            new { content = "Hello" });
        Assert.Equal(HttpStatusCode.Unauthorized, postResp.StatusCode);
    }

    [Fact]
    public async Task Comments_NonExistentRequest_ReturnsNotFound()
    {
        var getResp = await _adminClient.GetAsync("/api/requests/999999/comments");
        Assert.Equal(HttpStatusCode.NotFound, getResp.StatusCode);

        var postResp = await _adminClient.PostAsJsonAsync(
            "/api/requests/999999/comments",
            new { content = "Hello" });
        Assert.Equal(HttpStatusCode.NotFound, postResp.StatusCode);
    }

    [Fact]
    public async Task Employee_CanCommentAndReadOwnRequest_AndCannotAccessOthers()
    {
        // Initially empty
        var initial = await _aliceClient.GetFromJsonAsync<List<JsonElement>>($"/api/requests/{_aliceRequestId}/comments");
        Assert.NotNull(initial);
        Assert.Empty(initial!);

        // Bob cannot view or comment on Alice's request
        var bobGet = await _bobClient.GetAsync($"/api/requests/{_aliceRequestId}/comments");
        Assert.Equal(HttpStatusCode.Forbidden, bobGet.StatusCode);

        var bobPost = await _bobClient.PostAsJsonAsync(
            $"/api/requests/{_aliceRequestId}/comments",
            new { content = "Should be forbidden." });
        Assert.Equal(HttpStatusCode.Forbidden, bobPost.StatusCode);

        // Alice posts on her own request (trimmed content)
        var alicePost = await _aliceClient.PostAsJsonAsync(
            $"/api/requests/{_aliceRequestId}/comments",
            new { content = "  It happens mostly after sleep mode.  " });
        Assert.Equal(HttpStatusCode.Created, alicePost.StatusCode);

        var createdComment = await alicePost.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(_aliceRequestId, createdComment.GetProperty("serviceRequestId").GetInt32());
        Assert.Equal("Alice Johnson", createdComment.GetProperty("userName").GetString());
        Assert.Equal("Employee", createdComment.GetProperty("userRole").GetString());
        Assert.Equal("It happens mostly after sleep mode.", createdComment.GetProperty("content").GetString());
        Assert.EndsWith("Z", createdComment.GetProperty("createdAt").GetString());
    }

    [Fact]
    public async Task AdminAndEmployee_ConversationIsReturnedInChronologicalOrder()
    {
        var t1 = _clock.GetUtcNow();
        await PostCommentAsync(_aliceClient, _aliceRequestId, "First comment from employee.");

        _clock.AdvanceSeconds(30);
        await PostCommentAsync(_adminClient, _aliceRequestId, "Thanks, we are checking this.");

        _clock.AdvanceSeconds(30);
        await PostCommentAsync(_aliceClient, _aliceRequestId, "Appreciate the quick update!");

        // Admin also advances status to InProgress and Resolved; comments remain accessible.
        var inProgress = await _adminClient.PatchAsJsonAsync($"/api/requests/{_aliceRequestId}/status", new { status = "InProgress" });
        inProgress.EnsureSuccessStatusCode();

        _clock.AdvanceSeconds(30);
        await PostCommentAsync(_adminClient, _aliceRequestId, "Replacement keyboard ordered.");

        var aliceComments = await _aliceClient.GetFromJsonAsync<List<JsonElement>>($"/api/requests/{_aliceRequestId}/comments");
        var adminComments = await _adminClient.GetFromJsonAsync<List<JsonElement>>($"/api/requests/{_aliceRequestId}/comments");

        Assert.Equal(4, aliceComments!.Count);
        Assert.Equal(4, adminComments!.Count);

        Assert.Equal("First comment from employee.", aliceComments[0].GetProperty("content").GetString());
        Assert.Equal("Employee", aliceComments[0].GetProperty("userRole").GetString());
        Assert.Equal("Alice Johnson", aliceComments[0].GetProperty("userName").GetString());

        Assert.Equal("Thanks, we are checking this.", aliceComments[1].GetProperty("content").GetString());
        Assert.Equal("Admin", aliceComments[1].GetProperty("userRole").GetString());

        Assert.Equal("Appreciate the quick update!", aliceComments[2].GetProperty("content").GetString());
        Assert.Equal("Employee", aliceComments[2].GetProperty("userRole").GetString());

        Assert.Equal("Replacement keyboard ordered.", aliceComments[3].GetProperty("content").GetString());
        Assert.Equal("Admin", aliceComments[3].GetProperty("userRole").GetString());

        // Verify strictly non-decreasing timestamps starting at t1
        var firstTime = DateTimeOffset.Parse(aliceComments[0].GetProperty("createdAt").GetString()!);
        var lastTime = DateTimeOffset.Parse(aliceComments[3].GetProperty("createdAt").GetString()!);
        Assert.Equal(t1, firstTime);
        Assert.True(lastTime > firstTime);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n  ")]
    public async Task EmptyOrWhitespaceComment_ReturnsBadRequest(string content)
    {
        var response = await _aliceClient.PostAsJsonAsync(
            $"/api/requests/{_aliceRequestId}/comments",
            new { content });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains(problem.Errors.SelectMany(e => e.Value), msg => msg.Contains("required", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task NullAndTooLongComments_ReturnBadRequest()
    {
        var nullResp = await _aliceClient.PostAsJsonAsync(
            $"/api/requests/{_aliceRequestId}/comments",
            new { content = (string?)null });
        Assert.Equal(HttpStatusCode.BadRequest, nullResp.StatusCode);

        var tooLong = new string('x', 2001);
        var tooLongResp = await _aliceClient.PostAsJsonAsync(
            $"/api/requests/{_aliceRequestId}/comments",
            new { content = tooLong });
        Assert.Equal(HttpStatusCode.BadRequest, tooLongResp.StatusCode);

        // Exactly 2000 characters succeeds.
        var maxOk = new string('y', 2000);
        var okResp = await _aliceClient.PostAsJsonAsync(
            $"/api/requests/{_aliceRequestId}/comments",
            new { content = maxOk });
        Assert.Equal(HttpStatusCode.Created, okResp.StatusCode);
    }

    private async Task<HttpClient> RegisterEmployeeAsync(string fullName, string email)
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/register", new
        {
            fullName,
            email,
            password = "Password123"
        });
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString()!);
        return client;
    }

    private async Task<HttpClient> LoginAdminAsync()
    {
        var client = _factory.CreateClient();
        var resp = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = CustomWebApplicationFactory.TestAdminEmail,
            password = CustomWebApplicationFactory.TestAdminPassword
        });
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString()!);
        return client;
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

    private static async Task<JsonElement> PostCommentAsync(HttpClient client, int requestId, string content)
    {
        var resp = await client.PostAsJsonAsync($"/api/requests/{requestId}/comments", new { content });
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<JsonElement>();
    }
}
