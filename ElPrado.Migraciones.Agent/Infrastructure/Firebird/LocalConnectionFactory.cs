using FirebirdSql.Data.FirebirdClient;
using Microsoft.Extensions.Options;

namespace ElPrado.Migraciones.Agent.Infrastructure.Firebird;

public sealed class LocalConnectionFactory : ILocalConnectionFactory
{
    private readonly LocalDatabaseOptions _options;

    public LocalConnectionFactory(IOptions<LocalDatabaseOptions> options) => _options = options.Value;

    public Task<FbConnection> OpenAsync(CancellationToken cancellationToken) => OpenAsync(pooling: true, cancellationToken);

    public Task<FbConnection> OpenDedicatedAsync(CancellationToken cancellationToken) => OpenAsync(pooling: false, cancellationToken);

    private async Task<FbConnection> OpenAsync(bool pooling, CancellationToken cancellationToken)
    {
        var builder = new FbConnectionStringBuilder(_options.ConnectionString)
        {
            Pooling = pooling,
            ConnectionTimeout = _options.ConnectionTimeoutSeconds
        };
        var connection = new FbConnection(builder.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
