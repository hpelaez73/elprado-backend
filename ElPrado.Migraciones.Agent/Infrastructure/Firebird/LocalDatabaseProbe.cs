using Dapper;
using Microsoft.Extensions.Options;

namespace ElPrado.Migraciones.Agent.Infrastructure.Firebird;

public interface ILocalDatabaseProbe
{
    Task<LocalDatabaseProbeResult> CheckAsync(CancellationToken cancellationToken);
}

public sealed record LocalDatabaseProbeResult(bool IsAvailable, DatabaseFailureKind? Failure);

public sealed class LocalDatabaseProbe : ILocalDatabaseProbe
{
    private readonly ILocalConnectionFactory _connections;
    private readonly IOptions<LocalDatabaseOptions> _options;
    private readonly ILogger<LocalDatabaseProbe> _logger;

    public LocalDatabaseProbe(ILocalConnectionFactory connections, IOptions<LocalDatabaseOptions> options, ILogger<LocalDatabaseProbe> logger) =>
        (_connections, _options, _logger) = (connections, options, logger);

    public async Task<LocalDatabaseProbeResult> CheckAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = await _connections.OpenAsync(cancellationToken);
            await connection.ExecuteScalarAsync<int>(FirebirdCommand.Create("SELECT 1 FROM RDB$DATABASE", null, _options.Value.CommandTimeoutSeconds, cancellationToken));
            return new(true, null);
        }
        catch (Exception exception)
        {
            var failure = DatabaseFailureClassifier.Classify(exception);
            _logger.LogWarning("La sonda local Firebird falló con categoría {DatabaseFailureKind}", failure);
            return new(false, failure);
        }
    }
}
