using ElPrado.Migraciones.Api.Infrastructure.Firebird;
using Xunit;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class DatabaseFailureClassifierTests
{
    [Fact]
    public void Classify_falls_back_to_unknown() =>
        Assert.Equal(DatabaseFailureKind.DatabaseUnknown, DatabaseFailureClassifier.Classify(new InvalidOperationException()));

    [Fact]
    public void Classify_marks_timeout_without_exposing_exception_text() =>
        Assert.Equal(DatabaseFailureKind.DatabaseTimeout, DatabaseFailureClassifier.Classify(new TimeoutException("Password=secret")));
}
