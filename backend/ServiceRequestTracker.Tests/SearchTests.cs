using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace ServiceRequestTracker.Tests;

public class SearchTests : IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    private readonly MutableTimeProvider _clock;
    private readonly HttpClient _anonymousClient;
    private readonly HttpClient _kumarClient;
    private readonly HttpClient _priyaClient;
    private readonly HttpClient _adminClient;
    private readonly int _hardwareId;
    private readonly int _networkId;

    private readonly JsonElement _kumarLaptop;
    private readonly JsonElement _kumarSpecial;
    private readonly JsonElement _priyaNetwork;

    public SearchTests()
    {
        _clock = new MutableTimeProvider(new DateTimeOffset(2026, 8, 10, 10, 0, 0, TimeSpan.Zero));
        _factory = new CustomWebApplicationFactory(_clock);
        _anonymousClient = _factory.CreateClient();

        _kumarClient = RegisterEmployeeAsync("Rajesh Kumar", "kumar.rajesh@example.com").GetAwaiter().GetResult();
        _priyaClient = RegisterEmployeeAsync("Priya Sharma", "priya.sharma@example.com").GetAwaiter().GetResult();
        _adminClient = LoginAdminAsync().GetAwaiter().GetResult();

        var categories = _kumarClient.GetFromJsonAsync<List<JsonElement>>("/api/categories").GetAwaiter().GetResult()!;
        _hardwareId = categories.First(c => c.GetProperty("name").GetString() == "Hardware").GetProperty("id").GetInt32();
        _networkId = categories.First(c => c.GetProperty("name").GetString() == "Network").GetProperty("id").GetInt32();

        _kumarLaptop = CreateRequestAsync(_kumarClient, "Broken Laptop Display", "Screen flickers.", "High", _hardwareId).GetAwaiter().GetResult();
        _clock.AdvanceSeconds(5);
        _priyaNetwork = CreateRequestAsync(_priyaClient, "Office Network VPN Down", "Cannot reach VPN.", "Medium", _networkId).GetAwaiter().GetResult();
        _clock.AdvanceSeconds(5);
        _kumarSpecial = CreateRequestAsync(_kumarClient, "CPU usage at 100% on test_box", "High load on server.", "Low", _hardwareId).GetAwaiter().GetResult();

        // Advance one request to InProgress to test combined search + status filtering.
        var priyaId = _priyaNetwork.GetProperty("id").GetInt32();
        _adminClient.PatchAsJsonAsync($"/api/requests/{priyaId}/status", new { status = "InProgress" }).GetAwaiter().GetResult().EnsureSuccessStatusCode();
    }

    public void Dispose()
    {
        _anonymousClient.Dispose();
        _kumarClient.Dispose();
        _priyaClient.Dispose();
        _adminClient.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Search_Unauthenticated_ReturnsUnauthorized()
    {
        var response = await _anonymousClient.GetAsync("/api/requests?search=laptop");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Admin_SearchByExactAndPartialTicketNumber_ReturnsMatchingRequests()
    {
        var exactTicket = _priyaNetwork.GetProperty("ticketNumber").GetString()!; // SR-2026-0002
        var exact = await _adminClient.GetFromJsonAsync<List<JsonElement>>($"/api/requests?search={exactTicket}");
        Assert.Single(exact!);
        Assert.Equal(exactTicket, exact![0].GetProperty("ticketNumber").GetString());

        var partialDigits = await _adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=0002");
        Assert.Single(partialDigits!);
        Assert.Equal(exactTicket, partialDigits![0].GetProperty("ticketNumber").GetString());

        var yearPrefix = await _adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=sr-2026");
        Assert.Equal(3, yearPrefix!.Count);
    }

    [Fact]
    public async Task SearchByRequestTitle_IsCaseInsensitiveAndSupportsPartialMatches()
    {
        var adminMatches = await _adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=LAPTOP");
        Assert.Single(adminMatches!);
        Assert.Equal(_kumarLaptop.GetProperty("id").GetInt32(), adminMatches![0].GetProperty("id").GetInt32());

        // Search by title: "  network  " -> Priya's request.
        var priyaMatches = await _priyaClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=  network  ");
        Assert.Single(priyaMatches!);
        Assert.Equal(_priyaNetwork.GetProperty("id").GetInt32(), priyaMatches![0].GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task SearchByDescription_IsCaseInsensitiveSupportsPartialMatchesAndEnforcesOwnership()
    {
        // Admin matches description-only terms across employees (case-insensitive & partial).
        var adminFlickers = await _adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=FLICKERS");
        Assert.Single(adminFlickers!);
        Assert.Equal(_kumarLaptop.GetProperty("id").GetInt32(), adminFlickers![0].GetProperty("id").GetInt32());

        var adminCannotReach = await _adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=cannot%20reach");
        Assert.Single(adminCannotReach!);
        Assert.Equal(_priyaNetwork.GetProperty("id").GetInt32(), adminCannotReach![0].GetProperty("id").GetInt32());

        // Employee matches own request description.
        var kumarServer = await _kumarClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=server");
        Assert.Single(kumarServer!);
        Assert.Equal(_kumarSpecial.GetProperty("id").GetInt32(), kumarServer![0].GetProperty("id").GetInt32());

        // Ownership isolation: Kumar cannot match Priya's request via description.
        var kumarSearchesPriyaDesc = await _kumarClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=cannot%20reach");
        Assert.Empty(kumarSearchesPriyaDesc!);

        // Combined description search + status + category filters (AND semantics).
        var combined = await _adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search=cannot%20reach&status=InProgress&categoryId={_networkId}");
        Assert.Single(combined!);
        Assert.Equal(_priyaNetwork.GetProperty("id").GetInt32(), combined![0].GetProperty("id").GetInt32());

        var combinedNone = await _adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search=cannot%20reach&status=Open&categoryId={_networkId}");
        Assert.Empty(combinedNone!);
    }

    [Fact]
    public async Task SpecialWildcardCharactersInDescription_AreEscapedSafely()
    {
        var descWildcardReq = await CreateRequestAsync(
            _kumarClient,
            "Memory alert",
            "Usage spiked 80% on node_a",
            "Medium",
            _hardwareId);

        var percentMatches = await _adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search={Uri.EscapeDataString("80%")}");
        Assert.Single(percentMatches!);
        Assert.Equal(descWildcardReq.GetProperty("id").GetInt32(), percentMatches![0].GetProperty("id").GetInt32());

        var underscoreMatches = await _adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search={Uri.EscapeDataString("node_a")}");
        Assert.Single(underscoreMatches!);
        Assert.Equal(descWildcardReq.GetProperty("id").GetInt32(), underscoreMatches![0].GetProperty("id").GetInt32());

        var nonMatchingChar = await _adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search={Uri.EscapeDataString("nodeXa")}");
        Assert.Empty(nonMatchingChar!);
    }

    [Fact]
    public async Task Admin_CanSearchByEmployeeNameAndEmail_CaseInsensitively()
    {
        var byName = await _adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=kumar");
        Assert.Equal(2, byName!.Count);

        var byEmail = await _adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=PRIYA.SHARMA@EXAMPLE.COM");
        Assert.Single(byEmail!);
        Assert.Equal(_priyaNetwork.GetProperty("id").GetInt32(), byEmail![0].GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Employee_CannotSearchOtherEmployeesRequests_OrSearchByEmployeeNameOrEmail()
    {
        var priyaTicket = _priyaNetwork.GetProperty("ticketNumber").GetString()!;

        // Kumar cannot find Priya's request even with Priya's exact ticket number.
        var byOtherTicket = await _kumarClient.GetFromJsonAsync<List<JsonElement>>($"/api/requests?search={priyaTicket}");
        Assert.Empty(byOtherTicket!);

        // Kumar searching for his own name/email does not match because Employee search is restricted to ticketNumber & title.
        var byOwnName = await _kumarClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=Kumar");
        Assert.Empty(byOwnName!);

        var byOwnEmail = await _kumarClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=kumar.rajesh@example.com");
        Assert.Empty(byOwnEmail!);

        // Kumar searching for Priya's name or title returns empty.
        var byOtherName = await _kumarClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=Priya");
        Assert.Empty(byOtherName!);

        var byOtherTitle = await _kumarClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=Network");
        Assert.Empty(byOtherTitle!);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t  ")]
    public async Task EmptyOrWhitespaceSearch_ReturnsNormalAuthorizedCollection(string whitespace)
    {
        var encoded = Uri.EscapeDataString(whitespace);
        var kumarList = await _kumarClient.GetFromJsonAsync<List<JsonElement>>($"/api/requests?search={encoded}");
        Assert.Equal(2, kumarList!.Count);

        var adminList = await _adminClient.GetFromJsonAsync<List<JsonElement>>($"/api/requests?search={encoded}");
        Assert.Equal(3, adminList!.Count);
    }

    [Fact]
    public async Task NoMatchingRequests_ReturnsEmptyCollection()
    {
        var results = await _adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=nonexistent-keyword-xyz");
        Assert.NotNull(results);
        Assert.Empty(results);
    }

    [Fact]
    public async Task Search_CombinesWithStatusAndCategoryFiltersUsingAndSemantics()
    {
        // "SR-2026" matches all 3 requests, but InProgress + Network matches only Priya's request.
        var combined = await _adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search=SR-2026&status=InProgress&categoryId={_networkId}");
        Assert.Single(combined!);
        Assert.Equal(_priyaNetwork.GetProperty("id").GetInt32(), combined![0].GetProperty("id").GetInt32());

        // "SR-2026" + Open + Network matches nothing (Priya's Network request is InProgress).
        var none = await _adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search=SR-2026&status=Open&categoryId={_networkId}");
        Assert.Empty(none!);
    }

    [Fact]
    public async Task SpecialWildcardAndSqlCharacters_AreEscapedSafely()
    {
        // '%' should match only the literal "100%" title, not act as a wildcard matching all 3 requests.
        var percentMatches = await _adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search={Uri.EscapeDataString("100%")}");
        Assert.Single(percentMatches!);
        Assert.Equal(_kumarSpecial.GetProperty("id").GetInt32(), percentMatches![0].GetProperty("id").GetInt32());

        // '_' should match only literal "test_box", not act as a single-char wildcard.
        var underscoreMatches = await _adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search={Uri.EscapeDataString("test_box")}");
        Assert.Single(underscoreMatches!);
        Assert.Equal(_kumarSpecial.GetProperty("id").GetInt32(), underscoreMatches![0].GetProperty("id").GetInt32());

        // Searching "testAbox" or "_" alone should match only literal "_".
        var justUnderscore = await _adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=_");
        Assert.Single(justUnderscore!);

        // SQL injection-like input must safely return empty without error.
        var sqli = await _adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search={Uri.EscapeDataString("' OR 1=1; --")}");
        Assert.Empty(sqli!);
    }

    [Fact]
    public async Task ExcessivelyLongSearchQuery_ReturnsBadRequest()
    {
        var tooLong = new string('a', 151);
        var response = await _adminClient.GetAsync($"/api/requests?search={tooLong}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Contains("Search query cannot exceed 150 characters.", problem.Errors.SelectMany(e => e.Value));

        // Exactly 150 chars after trimming is accepted.
        var exactMax = $"  {new string('a', 150)}  ";
        var okResponse = await _adminClient.GetAsync($"/api/requests?search={Uri.EscapeDataString(exactMax)}");
        Assert.Equal(HttpStatusCode.OK, okResponse.StatusCode);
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
}

