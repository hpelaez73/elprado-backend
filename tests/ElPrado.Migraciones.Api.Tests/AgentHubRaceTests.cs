using System.Security.Claims;
using ElPrado.Migraciones.Api.Agents;
using ElPrado.Migraciones.Api.Authentication;
using ElPrado.Migraciones.Api.Hubs;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class AgentHubRaceTests : IClassFixture<MigrationApiFactory>
{
    private readonly MigrationApiFactory _factory;
    public AgentHubRaceTests(MigrationApiFactory factory) => _factory = factory;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Revocation_around_registration_aborts_and_removes_only_that_session(bool revokeBeforeRegistration)
    {
        var options = new MutableOptions();
        var inner = new AgentConnectionRegistry(options);
        var registry = new RevokingRegistry(inner, options, revokeBeforeRegistration);
        var context = new CallerContext();
        var hub = new AgentsHub(registry, _factory.Services.GetRequiredService<IAgentPingService>(),
            _factory.Services.GetRequiredService<IHubContext<AgentsHub>>(), NullLogger<AgentsHub>.Instance) { Context = context };
        await hub.OnConnectedAsync();
        Assert.True(context.Aborted);
        Assert.False(inner.IsCurrent("agent", "connection"));
        options.Enabled = true;
        inner.Register("agent", "new-connection", DateTimeOffset.UtcNow);
        await hub.OnDisconnectedAsync(null);
        Assert.True(inner.IsCurrent("agent", "new-connection"));
    }

    private sealed class MutableOptions : IOptionsMonitor<MigrationAuthenticationOptions>
    {
        public bool Enabled { get; set; } = true;
        public MigrationAuthenticationOptions CurrentValue => new() { Agents = new() { new AgentRegistration { AgentId = "agent", Enabled = Enabled } } };
        public MigrationAuthenticationOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<MigrationAuthenticationOptions, string?> listener) => null;
    }

    private sealed class RevokingRegistry : IAgentConnectionRegistry
    {
        private readonly AgentConnectionRegistry _inner;
        private readonly MutableOptions _options;
        private readonly bool _before;
        public RevokingRegistry(AgentConnectionRegistry inner, MutableOptions options, bool before) => (_inner, _options, _before) = (inner, options, before);
        public ActiveAgentConnection? Register(string agentId, string connectionId, DateTimeOffset connectedAtUtc)
        {
            if (_before) { _options.Enabled = false; _inner.InvalidateDisabledAgents(); }
            var displaced = _inner.Register(agentId, connectionId, connectedAtUtc);
            if (!_before) { _options.Enabled = false; _inner.InvalidateDisabledAgents(); }
            return displaced;
        }
        public bool Remove(string agentId, string connectionId) => _inner.Remove(agentId, connectionId);
        public bool IsCurrent(string agentId, string connectionId) => _inner.IsCurrent(agentId, connectionId);
        public bool IsEnabled(string agentId) => _inner.IsEnabled(agentId);
        public bool IsCurrentAndEnabled(string agentId, string connectionId) => _inner.IsCurrentAndEnabled(agentId, connectionId);
        public bool ExecuteIfCurrentAndEnabled(string agentId, string connectionId, Func<bool> action) => _inner.ExecuteIfCurrentAndEnabled(agentId, connectionId, action);
        public ActiveAgentConnection? GetCurrent(string agentId) => _inner.GetCurrent(agentId);
        public IReadOnlyCollection<ConnectedAgent> List() => _inner.List();
        public IReadOnlyCollection<ActiveAgentConnection> InvalidateDisabledAgents() => _inner.InvalidateDisabledAgents();
    }

    private sealed class CallerContext : HubCallerContext
    {
        public bool Aborted { get; private set; }
        public override string ConnectionId => "connection";
        public override string? UserIdentifier => "agent";
        public override ClaimsPrincipal User { get; } = new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, "agent") }));
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;
        public override void Abort() => Aborted = true;
    }
}
