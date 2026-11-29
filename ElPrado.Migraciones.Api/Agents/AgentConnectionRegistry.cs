using System.Collections.Concurrent;
using ElPrado.Migraciones.Api.Authentication;
using Microsoft.Extensions.Options;

namespace ElPrado.Migraciones.Api.Agents;

public sealed record ConnectedAgent(string AgentId, string Status, DateTimeOffset ConnectedAtUtc);

public sealed record ActiveAgentConnection(string AgentId, string ConnectionId, DateTimeOffset ConnectedAtUtc);

public interface IAgentConnectionRegistry
{
    ActiveAgentConnection? Register(string agentId, string connectionId, DateTimeOffset connectedAtUtc);
    bool Remove(string agentId, string connectionId);
    bool IsCurrent(string agentId, string connectionId);
    bool IsEnabled(string agentId);
    bool IsCurrentAndEnabled(string agentId, string connectionId);
    bool ExecuteIfCurrentAndEnabled(string agentId, string connectionId, Func<bool> action);
    ActiveAgentConnection? GetCurrent(string agentId);
    IReadOnlyCollection<ConnectedAgent> List();
    IReadOnlyCollection<ActiveAgentConnection> InvalidateDisabledAgents();
}

public sealed class AgentConnectionRegistry : IAgentConnectionRegistry
{
    private readonly ConcurrentDictionary<string, ActiveAgentConnection> _connections = new(StringComparer.Ordinal);
    private readonly IOptionsMonitor<MigrationAuthenticationOptions> _options;
    private readonly object _gate = new();

    public AgentConnectionRegistry(IOptionsMonitor<MigrationAuthenticationOptions> options)
    {
        _options = options;
    }

    public ActiveAgentConnection? Register(string agentId, string connectionId, DateTimeOffset connectedAtUtc)
    {
        lock (_gate)
        {
        var current = new ActiveAgentConnection(agentId, connectionId, connectedAtUtc);
        while (true)
        {
            if (!_connections.TryGetValue(agentId, out var previous))
            {
                if (_connections.TryAdd(agentId, current)) return null;
                continue;
            }
            if (_connections.TryUpdate(agentId, current, previous)) return previous;
        }
        }
    }

    public bool Remove(string agentId, string connectionId)
    {
        lock (_gate)
        {
        if (!_connections.TryGetValue(agentId, out var current) || current.ConnectionId != connectionId) return false;
        return ((ICollection<KeyValuePair<string, ActiveAgentConnection>>)_connections)
            .Remove(new KeyValuePair<string, ActiveAgentConnection>(agentId, current));
        }
    }

    public bool IsCurrent(string agentId, string connectionId) =>
        _connections.TryGetValue(agentId, out var current) && current.ConnectionId == connectionId;

    public bool IsCurrentAndEnabled(string agentId, string connectionId) =>
        IsCurrent(agentId, connectionId) && IsEnabled(agentId);

    public bool ExecuteIfCurrentAndEnabled(string agentId, string connectionId, Func<bool> action)
    {
        lock (_gate)
            return IsCurrentAndEnabled(agentId, connectionId) && action();
    }

    public ActiveAgentConnection? GetCurrent(string agentId) =>
        _connections.TryGetValue(agentId, out var current) && IsEnabled(agentId) ? current : null;

    public IReadOnlyCollection<ConnectedAgent> List() => _connections.Values
        .Where(connection => IsEnabled(connection.AgentId))
        .Select(connection => new ConnectedAgent(connection.AgentId, "Connected", connection.ConnectedAtUtc))
        .OrderBy(connection => connection.AgentId, StringComparer.Ordinal)
        .ToArray();

    public IReadOnlyCollection<ActiveAgentConnection> InvalidateDisabledAgents()
    {
        lock (_gate)
        {
        var invalidated = new List<ActiveAgentConnection>();
        foreach (var entry in _connections)
        {
            if (!IsEnabled(entry.Key) && _connections.TryRemove(entry)) invalidated.Add(entry.Value);
        }
        return invalidated;
        }
    }

    public bool IsEnabled(string agentId) => _options.CurrentValue.Agents.Any(agent =>
        agent.Enabled && string.Equals(agent.AgentId, agentId, StringComparison.Ordinal));

}
