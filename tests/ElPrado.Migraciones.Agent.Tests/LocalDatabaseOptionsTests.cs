using ElPrado.Migraciones.Agent.Infrastructure.Firebird;
using Microsoft.Extensions.Options;
using Xunit;

namespace ElPrado.Migraciones.Agent.Tests;

public sealed class LocalDatabaseOptionsTests
{
    [Fact]
    public void Validate_accepts_a_valid_external_connection_string() =>
        new LocalDatabaseOptions { ConnectionString = "Database=test;DataSource=localhost;User=SYSDBA;Password=external;" }.Validate();

    [Fact]
    public void Validate_rejects_missing_connection_string() =>
        Assert.Throws<OptionsValidationException>(() => new LocalDatabaseOptions().Validate());

    [Theory]
    [InlineData(0, 30, 300)]
    [InlineData(15, 0, 300)]
    [InlineData(15, 30, 0)]
    public void Validate_rejects_invalid_timeouts(int connectionTimeout, int commandTimeout, int migrationCommandTimeout) =>
        Assert.Throws<OptionsValidationException>(() => new LocalDatabaseOptions
        {
            ConnectionString = "Database=test;DataSource=localhost;User=SYSDBA;Password=external;",
            ConnectionTimeoutSeconds = connectionTimeout,
            CommandTimeoutSeconds = commandTimeout,
            MigrationCommandTimeoutSeconds = migrationCommandTimeout
        }.Validate());
}
