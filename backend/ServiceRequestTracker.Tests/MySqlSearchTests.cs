using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace ServiceRequestTracker.Tests;

[CollectionDefinition("MySqlIntegration", DisableParallelization = true)]
public class MySqlIntegrationCollection { }

[Collection("MySqlIntegration")]
public class MySqlSearchTests
{
    [Fact]
    public async Task MySql_CaseInsensitiveAndWildcardEscapedSearch_WorksAcrossRoles()
    {
        var connectionString = MySqlTicketNumberTests.ResolveMySqlTestConnectionString();
        Assert.False(string.IsNullOrWhiteSpace(connectionString));

        await MySqlTicketNumberTests.ResetTestDatabaseAsync(connectionString!);

        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero));
        await using var factory = new MySqlTicketNumberTests.MySqlWebApplicationFactory(connectionString!, clock);

        using var kumarClient = factory.CreateClient();
        using var priyaClient = factory.CreateClient();
        using var adminClient = factory.CreateClient();

        var kumarReg = await kumarClient.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Arjun Kumar",
            email = "arjun.kumar@example.com",
            password = "Password123"
        });
        kumarReg.EnsureSuccessStatusCode();
        kumarClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            (await kumarReg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!);

        var priyaReg = await priyaClient.PostAsJsonAsync("/api/auth/register", new
        {
            fullName = "Priya Nair",
            email = "priya.nair@example.com",
            password = "Password123"
        });
        priyaReg.EnsureSuccessStatusCode();
        priyaClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            (await priyaReg.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!);

        var adminLogin = await adminClient.PostAsJsonAsync("/api/auth/login", new
        {
            email = CustomWebApplicationFactory.TestAdminEmail,
            password = CustomWebApplicationFactory.TestAdminPassword
        });
        adminLogin.EnsureSuccessStatusCode();
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            (await adminLogin.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()!);

        var cats = await kumarClient.GetFromJsonAsync<List<JsonElement>>("/api/categories");
        var hardwareId = cats!.First(c => c.GetProperty("name").GetString() == "Hardware").GetProperty("id").GetInt32();

        var req1 = await kumarClient.PostAsJsonAsync("/api/requests", new
        {
            title = "Disk 95% full on build_agent\\01",
            description = "Need cleanup.",
            priority = "High",
            categoryId = hardwareId
        });
        Assert.Equal(HttpStatusCode.Created, req1.StatusCode);

        var req2 = await priyaClient.PostAsJsonAsync("/api/requests", new
        {
            title = "Laptop battery swollen",
            description = "Replace battery.",
            priority = "Medium",
            categoryId = hardwareId
        });
        Assert.Equal(HttpStatusCode.Created, req2.StatusCode);

        // Literal % and _ and \ must not act as SQL wildcards on MySQL 8.0.
        var percentResults = await adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search={Uri.EscapeDataString("95%")}");
        Assert.Single(percentResults!);

        var underscoreResults = await adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search={Uri.EscapeDataString("build_agent")}");
        Assert.Single(underscoreResults!);

        var backslashResults = await adminClient.GetFromJsonAsync<List<JsonElement>>(
            $"/api/requests?search={Uri.EscapeDataString(@"agent\01")}");
        Assert.Single(backslashResults!);

        // Admin case-insensitive employee name & email search on MySQL.
        var adminByName = await adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=KUMAR");
        Assert.Single(adminByName!);

        var adminByEmail = await adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=PRIYA.NAIR@EXAMPLE.COM");
        Assert.Single(adminByEmail!);

        // Employee cannot match by employee name or email on MySQL.
        var empByName = await kumarClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=Kumar");
        Assert.Empty(empByName!);

        // Description search works case-insensitively on MySQL and enforces ownership.
        var adminByDesc1 = await adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=CLEANUP");
        Assert.Single(adminByDesc1!);

        var adminByDesc2 = await adminClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=replace");
        Assert.Single(adminByDesc2!);

        var empByOwnDesc = await kumarClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=cleanup");
        Assert.Single(empByOwnDesc!);

        var empByOtherDesc = await kumarClient.GetFromJsonAsync<List<JsonElement>>("/api/requests?search=replace");
        Assert.Empty(empByOtherDesc!);
    }
}

