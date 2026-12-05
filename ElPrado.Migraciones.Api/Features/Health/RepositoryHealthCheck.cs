using Dapper;
using ElPrado.Migraciones.Api.Infrastructure.Firebird;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace ElPrado.Migraciones.Api.Features.Health;

public sealed class RepositoryHealthCheck : IHealthCheck
{
    private readonly IRepositoryConnectionFactory _connections;
    private readonly IOptions<MigrationRepositoryOptions> _options;
    private readonly ILogger<RepositoryHealthCheck> _logger;

    public RepositoryHealthCheck(IRepositoryConnectionFactory connections, IOptions<MigrationRepositoryOptions> options, ILogger<RepositoryHealthCheck> logger) =>
        (_connections, _options, _logger) = (connections, options, logger);

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var connection = await _connections.OpenAsync(cancellationToken);
            await connection.ExecuteScalarAsync<int>(FirebirdCommand.Create("SELECT 1 FROM RDB$DATABASE", null, _options.Value.CommandTimeoutSeconds, cancellationToken));
            return HealthCheckResult.Healthy("El repositorio Firebird está disponible.");
        }
        catch (Exception exception)
        {
            var failure = DatabaseFailureClassifier.Classify(exception);
            _logger.LogWarning("La sonda del repositorio Firebird falló con categoría {DatabaseFailureKind}", failure);
            return HealthCheckResult.Unhealthy("El repositorio Firebird no está disponible.", data: new Dictionary<string, object> { ["category"] = failure.ToString() });
        }
    }
}
