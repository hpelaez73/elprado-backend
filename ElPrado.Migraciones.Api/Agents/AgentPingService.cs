using System.Collections.Concurrent;
using System.Diagnostics;
using ElPrado.Migraciones.Api.Authentication;
using ElPrado.Migraciones.Api.Hubs;
using ElPrado.Migraciones.Contracts;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace ElPrado.Migraciones.Api.Agents;

public interface IAgentPingService
{
    Task<AgentPingResult?> PingAsync(string agentId, CancellationToken cancellationToken);
    bool AcceptPong(string agentId, string connectionId, AgentPong pong);
    void CancelForConnection(string connectionId);
}

public sealed class AgentPingService : IAgentPingService
{
    private readonly IAgentConnectionRegistry _registry;
    private readonly IHubContext<AgentsHub> _hub;
    private readonly IOptionsMonitor<MigrationAuthenticationOptions> _options;
    private readonly ConcurrentDictionary<string, PendingPing> _pending = new(StringComparer.Ordinal);

    public AgentPingService(IAgentConnectionRegistry registry, IHubContext<AgentsHub> hub, IOptionsMonitor<MigrationAuthenticationOptions> options)
        => (_registry, _hub, _options) = (registry, hub, options);

    public async Task<AgentPingResult?> PingAsync(string agentId, CancellationToken cancellationToken)
    {
        var connection = _registry.GetCurrent(agentId);
        if (connection is null) return null;
        var requestedAt = DateTimeOffset.UtcNow;
        var correlationId = Guid.NewGuid().ToString("N");
        var pending = new PendingPing(connection.ConnectionId, requestedAt, Stopwatch.GetTimestamp());
        if (!_pending.TryAdd(correlationId, pending)) throw new InvalidOperationException("No se pudo iniciar el ping.");
        try
        {
            if (!_registry.IsCurrentAndEnabled(agentId, connection.ConnectionId)) return null;
            await _hub.Clients.Client(connection.ConnectionId).SendAsync("Ping", new AgentPing(correlationId, requestedAt), cancellationToken);
            var timeout = TimeSpan.FromSeconds(_options.CurrentValue.AgentCommunication.PingTimeoutSeconds);
            return await pending.Completion.Task.WaitAsync(timeout, cancellationToken);
        }
        finally { _pending.TryRemove(correlationId, out _); }
    }

    public bool AcceptPong(string agentId, string connectionId, AgentPong pong)
    {
        return _registry.ExecuteIfCurrentAndEnabled(agentId, connectionId, () =>
        {
            if (!_pending.TryGetValue(pong.CorrelationId, out var pending) || pending.ConnectionId != connectionId)
                return false;
            var receivedAt = DateTimeOffset.UtcNow;
            var elapsed = Stopwatch.GetElapsedTime(pending.StartTimestamp).TotalMilliseconds;
            return pending.Completion.TrySetResult(new AgentPingResult(pong.CorrelationId, pending.RequestedAtUtc, pong.RespondedAtUtc, receivedAt, (long)Math.Round(elapsed)));
        });
    }

    public void CancelForConnection(string connectionId)
    {
        foreach (var entry in _pending.Where(pair => pair.Value.ConnectionId == connectionId))
            entry.Value.Completion.TrySetCanceled();
    }

    private sealed class PendingPing
    {
        public PendingPing(string connectionId, DateTimeOffset requestedAtUtc, long startTimestamp) => (ConnectionId, RequestedAtUtc, StartTimestamp) = (connectionId, requestedAtUtc, startTimestamp);
        public string ConnectionId { get; }
        public DateTimeOffset RequestedAtUtc { get; }
        public long StartTimestamp { get; }
        public TaskCompletionSource<AgentPingResult> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
