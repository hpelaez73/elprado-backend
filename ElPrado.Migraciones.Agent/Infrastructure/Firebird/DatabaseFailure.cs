using FirebirdSql.Data.FirebirdClient;

namespace ElPrado.Migraciones.Agent.Infrastructure.Firebird;

public enum DatabaseFailureKind
{
    DatabaseUnavailable, DatabaseAuthenticationFailed, DatabaseTimeout, DatabaseLockConflict,
    DatabaseConstraintViolation, DatabaseSchemaMismatch, DatabaseUnknown
}

public static class DatabaseFailureClassifier
{
    public static DatabaseFailureKind Classify(Exception exception) => exception switch
    {
        OperationCanceledException or TimeoutException => DatabaseFailureKind.DatabaseTimeout,
        FbException { ErrorCode: 335544336 or 335544721 } => DatabaseFailureKind.DatabaseAuthenticationFailed,
        FbException { ErrorCode: 335544345 or 335544451 } => DatabaseFailureKind.DatabaseLockConflict,
        FbException { ErrorCode: 335544466 or 335544558 } => DatabaseFailureKind.DatabaseConstraintViolation,
        FbException { ErrorCode: 335544569 or 335544351 } => DatabaseFailureKind.DatabaseSchemaMismatch,
        FbException => DatabaseFailureKind.DatabaseUnavailable,
        System.Net.Sockets.SocketException => DatabaseFailureKind.DatabaseUnavailable,
        _ => DatabaseFailureKind.DatabaseUnknown
    };
}
