using ElPrado.Migraciones.Api.Authentication;
using ElPrado.Migraciones.Api.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace ElPrado.Migraciones.Api.Agents;

internal sealed class AgentRevocationMonitor : IHostedService, IDisposable
{
    private readonly IOptionsMonitor<MigrationAuthenticationOptions> _options;
    private readonly IAgentConnectionRegistry _registry;
    private readonly IAgentPingService _pings;
    private readonly IHubContext<AgentsHub> _hub;
    private readonly ILogger<AgentRevocationMonitor> _logger;
    private IDisposable? _subscription;

    public AgentRevocationMonitor(IOptionsMonitor<MigrationAuthenticationOptions> options, IAgentConnectionRegistry registry, IAgentPingService pings, IHubContext<AgentsHub> hub, ILogger<AgentRevocationMonitor> logger)
        => (_options, _registry, _pings, _hub, _logger) = (options, registry, pings, hub, logger);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _subscription = _options.OnChange(options => { _ = CloseRevokedAsync(); });
        return Task.CompletedTask;
    }

    private async Task CloseRevokedAsync()
    {
        var revoked = _registry.InvalidateDisabledAgents();
        foreach (var connection in revoked)
            _pings.CancelForConnection(connection.ConnectionId);
        foreach (var connection in revoked)
        {
            try { await _hub.Clients.Client(connection.ConnectionId).SendAsync("CloseConnection", "CredentialsRejected"); }
            catch (Exception) { _logger.LogWarning("Could not notify revoked migration agent {AgentId}", connection.AgentId); }
            _logger.LogInformation("Migration agent {AgentId} was revoked", connection.AgentId);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public void Dispose() => _subscription?.Dispose();
}
