using ElPrado.Migraciones.Agent.Communication;

namespace ElPrado.Migraciones.Agent.Workers;

public sealed class AgentWorker : BackgroundService
{
    private readonly ILogger<AgentWorker> _logger;
    private readonly IAgentHubConnectionService? _connection;

    public AgentWorker(ILogger<AgentWorker> logger, IAgentHubConnectionService? connection = null)
    {
        _logger = logger; _connection = connection;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Migration agent started");

        try
        {
            if (_connection is not null) await _connection.StartAsync(stoppingToken);
            await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Expected when the host is stopping.
        }
        finally
        {
            if (_connection is not null) await _connection.StopAsync(CancellationToken.None);
            _logger.LogInformation("Migration agent stopped");
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_connection is not null) await _connection.StopAsync(cancellationToken);
        await base.StopAsync(cancellationToken);
    }
}
