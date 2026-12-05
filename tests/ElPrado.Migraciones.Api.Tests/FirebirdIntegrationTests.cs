using Dapper;
using FirebirdSql.Data.FirebirdClient;
using Xunit;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class FirebirdIntegrationTests
{
    [Fact]
    public async Task External_ephemeral_firebird_can_open_and_answer_probe_when_configured()
    {
        var connectionString = Environment.GetEnvironmentVariable("FIREBIRD_INTEGRATION_CONNECTION");
        if (string.IsNullOrWhiteSpace(connectionString)) return;

        await using var connection = new FbConnection(connectionString);
        await connection.OpenAsync();
        var result = await connection.ExecuteScalarAsync<int>("SELECT 1 FROM RDB$DATABASE");

        Assert.Equal(1, result);
    }
}
