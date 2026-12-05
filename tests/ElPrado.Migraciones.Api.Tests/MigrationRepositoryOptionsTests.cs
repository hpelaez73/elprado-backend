using ElPrado.Migraciones.Api.Infrastructure.Firebird;
using Microsoft.Extensions.Options;
using Xunit;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class MigrationRepositoryOptionsTests
{
    [Fact]
    public void Validate_accepts_a_valid_external_connection_string() =>
        new MigrationRepositoryOptions { ConnectionString = "Database=test;DataSource=localhost;User=SYSDBA;Password=external;" }.Validate();

    [Theory]
    [InlineData(0, 30)]
    [InlineData(15, 0)]
    public void Validate_rejects_invalid_timeouts(int connectionTimeout, int commandTimeout) =>
        Assert.Throws<OptionsValidationException>(() => new MigrationRepositoryOptions
        {
            ConnectionString = "Database=test;DataSource=localhost;User=SYSDBA;Password=external;",
            ConnectionTimeoutSeconds = connectionTimeout,
            CommandTimeoutSeconds = commandTimeout
        }.Validate());

    [Fact]
    public void Validate_rejects_missing_connection_string() =>
        Assert.Throws<OptionsValidationException>(() => new MigrationRepositoryOptions().Validate());
}
