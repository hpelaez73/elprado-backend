using FirebirdSql.Data.FirebirdClient;

namespace ElPrado.Migraciones.Agent.Infrastructure.Firebird;

public interface ILocalConnectionFactory
{
    Task<FbConnection> OpenAsync(CancellationToken cancellationToken);
    Task<FbConnection> OpenDedicatedAsync(CancellationToken cancellationToken);
}
