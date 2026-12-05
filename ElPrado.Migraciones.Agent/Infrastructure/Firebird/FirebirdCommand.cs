using System.Data;
using Dapper;

namespace ElPrado.Migraciones.Agent.Infrastructure.Firebird;

public static class FirebirdCommand
{
    public static CommandDefinition Create(string sql, object? parameters, int timeoutSeconds, CancellationToken cancellationToken, IDbTransaction? transaction = null) =>
        new(sql, parameters, transaction, timeoutSeconds, CommandType.Text, CommandFlags.None, cancellationToken);
}
