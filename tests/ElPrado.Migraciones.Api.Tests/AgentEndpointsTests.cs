using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using ElPrado.Migraciones.Api.Agents;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ElPrado.Migraciones.Contracts;
using Xunit;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class AgentEndpointsTests : IClassFixture<MigrationApiFactory>
{
    private readonly MigrationApiFactory _factory;
    public AgentEndpointsTests(MigrationApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Admin_can_list_presence_without_transport_or_secret_fields()
    {
        var registry = _factory.Services.GetRequiredService<IAgentConnectionRegistry>();
        registry.Register("agent-one", "private-connection", DateTimeOffset.UtcNow);
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await Token(client, "/auth/admin/login", new { username = "admin", password = "test-password" }));
        var response = await client.GetAsync("/agents");
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("agent-one", body);
        Assert.DoesNotContain("private-connection", body);
        Assert.DoesNotContain("token", body, StringComparison.OrdinalIgnoreCase);
        registry.Remove("agent-one", "private-connection");
    }

    [Fact]
    public async Task Agent_cannot_list_or_ping_administrative_presence()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await Token(client, "/auth/agent/token", new { agentId = "agent-one", agentSecret = "test-password" }));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/agents")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/agents/agent-one/ping", null)).StatusCode);
    }

    [Fact]
    public async Task Missing_agent_ping_returns_not_found_for_admin()
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await Token(client, "/auth/admin/login", new { username = "admin", password = "test-password" }));
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/agents/missing/ping", null)).StatusCode);
    }

    [Theory]
    [InlineData(false, HttpStatusCode.OK)]
    [InlineData(true, HttpStatusCode.GatewayTimeout)]
    public async Task Admin_ping_maps_result_and_timeout(bool timeout, HttpStatusCode expected)
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IAgentPingService>();
            services.AddSingleton<IAgentPingService>(new PingStub(timeout));
        }));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await Token(client, "/auth/admin/login", new { username = "admin", password = "test-password" }));
        using var response = await client.PostAsync("/agents/agent-one/ping", null);
        Assert.Equal(expected, response.StatusCode);
        if (!timeout)
        {
            var body = await response.Content.ReadFromJsonAsync<AgentPingResult>();
            Assert.Equal("correlation", body!.CorrelationId);
        }
    }

    private sealed class PingStub : IAgentPingService
    {
        private readonly bool _timeout;
        public PingStub(bool timeout) => _timeout = timeout;
        public Task<AgentPingResult?> PingAsync(string agentId, CancellationToken cancellationToken) =>
            _timeout ? Task.FromException<AgentPingResult?>(new TimeoutException()) :
            Task.FromResult<AgentPingResult?>(new AgentPingResult("correlation", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, 1));
        public bool AcceptPong(string agentId, string connectionId, AgentPong pong) => false;
        public void CancelForConnection(string connectionId) { }
    }

    private static async Task<string> Token(HttpClient client, string path, object request) =>
        (await (await client.PostAsJsonAsync(path, request)).Content.ReadFromJsonAsync<TokenResponse>())!.AccessToken;
    private sealed record TokenResponse(string AccessToken);
}
