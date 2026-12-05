using FirebirdSql.Data.FirebirdClient;

namespace ElPrado.Migraciones.Api.Infrastructure.Firebird;

public interface IRepositoryConnectionFactory
{
    Task<FbConnection> OpenAsync(CancellationToken cancellationToken);
}
