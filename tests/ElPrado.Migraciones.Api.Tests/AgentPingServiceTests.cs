using ElPrado.Migraciones.Api.Agents;
using ElPrado.Migraciones.Api.Authentication;
using ElPrado.Migraciones.Api.Hubs;
using ElPrado.Migraciones.Contracts;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using Xunit;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class AgentPingServiceTests
{
    [Fact]
    public async Task Displaced_and_revoked_sessions_cannot_complete_a_ping()
    {
        var options = new MutableOptions();
        var registry = new AgentConnectionRegistry(options);
        var hub = new HubStub();
        var service = new AgentPingService(registry, hub, options);
        registry.Register("agent", "old", DateTimeOffset.UtcNow);
        var first = service.PingAsync("agent", CancellationToken.None);
        var ping = await hub.Proxy.NextPing.Task;
        registry.Register("agent", "new", DateTimeOffset.UtcNow);
        Assert.False(service.AcceptPong("agent", "old", new AgentPong(ping.CorrelationId, DateTimeOffset.UtcNow)));
        service.CancelForConnection("old");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);

        hub.Proxy.NextPing = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = service.PingAsync("agent", CancellationToken.None);
        ping = await hub.Proxy.NextPing.Task;
        options.Enabled = false;
        Assert.False(service.AcceptPong("agent", "new", new AgentPong(ping.CorrelationId, DateTimeOffset.UtcNow)));
        service.CancelForConnection("new");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);
    }

    [Fact]
    public async Task Valid_pong_uses_local_elapsed_time_instead_of_agent_clock()
    {
        var options = new MutableOptions();
        var registry = new AgentConnectionRegistry(options);
        var hub = new HubStub();
        var service = new AgentPingService(registry, hub, options);
        registry.Register("agent", "connection", DateTimeOffset.UtcNow);
        var resultTask = service.PingAsync("agent", CancellationToken.None);
        var ping = await hub.Proxy.NextPing.Task;
        var agentTime = DateTimeOffset.UtcNow.AddYears(-10);
        Assert.True(service.AcceptPong("agent", "connection", new AgentPong(ping.CorrelationId, agentTime)));
        var result = await resultTask;
        Assert.NotNull(result);
        Assert.Equal(agentTime, result.RespondedAtUtc);
        Assert.InRange(result.RoundTripMs, 0, 5000);
        Assert.False(service.AcceptPong("agent", "connection", new AgentPong(ping.CorrelationId, agentTime)));
    }

    [Fact]
    public async Task Missing_and_timed_out_ping_leave_no_pending_correlation_or_disconnect()
    {
        var options = new MutableOptions();
        var registry = new AgentConnectionRegistry(options);
        var hub = new HubStub();
        var service = new AgentPingService(registry, hub, options);
        Assert.Null(await service.PingAsync("agent", CancellationToken.None));
        registry.Register("agent", "connection", DateTimeOffset.UtcNow);
        var result = service.PingAsync("agent", CancellationToken.None);
        var ping = await hub.Proxy.NextPing.Task;
        await Assert.ThrowsAsync<TimeoutException>(() => result);
        Assert.False(service.AcceptPong("agent", "connection", new AgentPong(ping.CorrelationId, DateTimeOffset.UtcNow)));
        Assert.True(registry.IsCurrent("agent", "connection"));
    }

    private sealed class MutableOptions : IOptionsMonitor<MigrationAuthenticationOptions>
    {
        public bool Enabled { get; set; } = true;
        public MigrationAuthenticationOptions CurrentValue => new() { Agents = new() { new AgentRegistration { AgentId = "agent", Enabled = Enabled } }, AgentCommunication = new() { PingTimeoutSeconds = 1 } };
        public MigrationAuthenticationOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<MigrationAuthenticationOptions, string?> listener) => null;
    }

    private sealed class HubStub : IHubContext<AgentsHub>, IHubClients, IGroupManager
    {
        public ProxyStub Proxy { get; } = new();
        IHubClients IHubContext<AgentsHub>.Clients => this;
        IGroupManager IHubContext<AgentsHub>.Groups => this;
        public IClientProxy All => Proxy;
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => Proxy;
        public IClientProxy Client(string connectionId) => Proxy;
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => Proxy;
        public IClientProxy Group(string groupName) => Proxy;
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => Proxy;
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => Proxy;
        public IClientProxy User(string userId) => Proxy;
        public IClientProxy Users(IReadOnlyList<string> userIds) => Proxy;
        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class ProxyStub : IClientProxy
    {
        public TaskCompletionSource<AgentPing> NextPing { get; set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
        {
            if (method == "Ping") NextPing.TrySetResult((AgentPing)args[0]!);
            return Task.CompletedTask;
        }
    }
}
