using System.Security.Claims;
using ElPrado.Migraciones.Api.Agents;
using ElPrado.Migraciones.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ElPrado.Migraciones.Api.Hubs;

[Authorize(Policy = "AgentOnly")]
public sealed class AgentsHub : Hub
{
    private readonly IAgentConnectionRegistry _registry;
    private readonly IAgentPingService _pings;
    private readonly IHubContext<AgentsHub> _hub;
    private readonly ILogger<AgentsHub> _logger;

    public AgentsHub(IAgentConnectionRegistry registry, IAgentPingService pings, IHubContext<AgentsHub> hub, ILogger<AgentsHub> logger)
        => (_registry, _pings, _hub, _logger) = (registry, pings, hub, logger);

    public override async Task OnConnectedAsync()
    {
        var agentId = GetAgentId();
        if (!_registry.IsEnabled(agentId))
        {
            Context.Abort();
            return;
        }
        var displaced = _registry.Register(agentId, Context.ConnectionId, DateTimeOffset.UtcNow);
        if (displaced is not null)
        {
            _pings.CancelForConnection(displaced.ConnectionId);
            try { await _hub.Clients.Client(displaced.ConnectionId).SendAsync("CloseConnection", "Replaced"); }
            catch (Exception) { _logger.LogWarning("Could not notify replaced migration agent {AgentId}", agentId); }
            _logger.LogInformation("Migration agent {AgentId} connection was replaced", agentId);
        }
        if (!_registry.IsCurrentAndEnabled(agentId, Context.ConnectionId))
        {
            _registry.Remove(agentId, Context.ConnectionId);
            _pings.CancelForConnection(Context.ConnectionId);
            Context.Abort();
            return;
        }
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        var agentId = GetAgentId();
        _registry.Remove(agentId, Context.ConnectionId);
        _pings.CancelForConnection(Context.ConnectionId);
        if (exception is not null) _logger.LogWarning("Migration agent {AgentId} disconnected with an error", agentId);
        return base.OnDisconnectedAsync(exception);
    }

    public Task Pong(AgentPong pong)
    {
        var agentId = GetAgentId();
        if (!_pings.AcceptPong(agentId, Context.ConnectionId, pong)) throw new HubException("Pong rechazado.");
        return Task.CompletedTask;
    }

    private string GetAgentId() => Context.User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? Context.User?.FindFirstValue("sub")
        ?? throw new HubException("Identidad de agente ausente.");
}
