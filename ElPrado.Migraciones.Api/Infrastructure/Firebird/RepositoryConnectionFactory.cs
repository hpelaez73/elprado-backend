using FirebirdSql.Data.FirebirdClient;
using Microsoft.Extensions.Options;

namespace ElPrado.Migraciones.Api.Infrastructure.Firebird;

public sealed class RepositoryConnectionFactory : IRepositoryConnectionFactory
{
    private readonly MigrationRepositoryOptions _options;

    public RepositoryConnectionFactory(IOptions<MigrationRepositoryOptions> options) => _options = options.Value;

    public async Task<FbConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var builder = new FbConnectionStringBuilder(_options.ConnectionString)
        {
            Pooling = true,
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
