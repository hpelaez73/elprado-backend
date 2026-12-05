using FirebirdSql.Data.FirebirdClient;
using Microsoft.Extensions.Options;

namespace ElPrado.Migraciones.Agent.Infrastructure.Firebird;

public sealed class LocalDatabaseOptions
{
    public const string SectionName = "LocalDatabase";
    public string ConnectionString { get; set; } = string.Empty;
    public int ConnectionTimeoutSeconds { get; init; } = 15;
    public int CommandTimeoutSeconds { get; init; } = 30;
    public int MigrationCommandTimeoutSeconds { get; init; } = 300;

    public void Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(ConnectionString)) errors.Add("ConnectionStrings:LocalDatabase es obligatorio.");
        else { try { _ = new FbConnectionStringBuilder(ConnectionString); } catch (ArgumentException) { errors.Add("ConnectionStrings:LocalDatabase no es una cadena Firebird válida."); } }
        if (ConnectionTimeoutSeconds is < 1 or > 300) errors.Add("ConnectionTimeoutSeconds debe estar entre 1 y 300.");
        if (CommandTimeoutSeconds is < 1 or > 3600) errors.Add("CommandTimeoutSeconds debe estar entre 1 y 3600.");
        if (MigrationCommandTimeoutSeconds is < 1 or > 3600) errors.Add("MigrationCommandTimeoutSeconds debe estar entre 1 y 3600.");
        if (errors.Count > 0) throw new OptionsValidationException(SectionName, typeof(LocalDatabaseOptions), errors);
    }
}
