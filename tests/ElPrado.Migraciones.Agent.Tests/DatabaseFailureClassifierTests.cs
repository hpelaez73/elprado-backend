using ElPrado.Migraciones.Agent.Infrastructure.Firebird;
using Xunit;

namespace ElPrado.Migraciones.Agent.Tests;

public sealed class DatabaseFailureClassifierTests
{
    [Fact]
    public void Classify_falls_back_to_unknown() =>
        Assert.Equal(DatabaseFailureKind.DatabaseUnknown, DatabaseFailureClassifier.Classify(new InvalidOperationException()));
}
