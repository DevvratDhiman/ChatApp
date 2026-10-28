
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Hosting;

namespace ChatApp.Api.Tests;

public class ApiTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ApiTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetRoot_ReturnsRunningStatus()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<RootResponse>();

        Assert.NotNull(body);
        Assert.Equal("ChatApp API", body.application);
        Assert.Equal("Running", body.status);
    }

    [Fact]
    public async Task PostMessage_WithMissingUser_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/messages",
            new { user = "", text = "Hello" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PostMessage_WithMissingText_ReturnsBadRequest()
    {
        using var client = _factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/messages",
            new { user = "Devvrat", text = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetMessages_WithoutDatabaseConfiguration_Returns500()
    {
        using var factory = CreateFactoryWithoutDatabase();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/messages");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    [Fact]
    public async Task DatabaseHealth_WithoutConfiguration_Returns500()
    {
        using var factory = CreateFactoryWithoutDatabase();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/database");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    private WebApplicationFactory<Program> CreateFactoryWithoutDatabase()
    {
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:ChatApp"] = null
                    });
            });
        });
    }

    private sealed record RootResponse(string application, string status);
}
