using Dapper;
using FirebirdSql.Data.FirebirdClient;
using Microsoft.Extensions.Configuration;
using System.Data;

namespace ElPrado.Data
{
    public sealed class DbContext : IDisposable
    {
        private readonly IDbConnection _connection;
        private readonly IDbTransaction _transaction;
        private bool transaccionActiva = false;

        public DbContext(IConfiguration configuration)
        {
            DefaultTypeMap.MatchNamesWithUnderscores = true;

            SqlMapper.AddTypeHandler(new SqlDateOnlyTypeHandler());
            SqlMapper.AddTypeHandler(new SqlTimeOnlyTypeHandler());

            string configuredConnectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Falta configurar ConnectionStrings:DefaultConnection.");
            string firebirdUser = Environment.GetEnvironmentVariable("FIREBIRD_USER")
                ?? throw new InvalidOperationException("Falta configurar la variable de entorno FIREBIRD_USER.");
            string firebirdPassword = Environment.GetEnvironmentVariable("FIREBIRD_PASSWORD")
                ?? throw new InvalidOperationException("Falta configurar la variable de entorno FIREBIRD_PASSWORD.");

            if (string.IsNullOrWhiteSpace(firebirdUser) || string.IsNullOrWhiteSpace(firebirdPassword))
                throw new InvalidOperationException("FIREBIRD_USER y FIREBIRD_PASSWORD deben tener valores no vacíos.");

            FbConnectionStringBuilder connectionStringBuilder = new(configuredConnectionString)
            {
                UserID = firebirdUser,
                Password = firebirdPassword
            };

            _connection = new FbConnection(connectionStringBuilder.ToString());
            _connection.Open();

            _transaction = _connection.BeginTransaction();
            transaccionActiva = true;
        }

        public void Commit()
        {
            _transaction.Commit();
            transaccionActiva = false;
        }

        public void Rollback()
        {
            if (transaccionActiva) _transaction.Rollback();
            transaccionActiva = false;
        }

        public async Task CommitAsync()
        {
            await Task.Run(() => _transaction.Commit());
            transaccionActiva = false;
        }

        public async Task RollbackAsync()
        {
            if (transaccionActiva) await Task.Run(() => _transaction.Rollback());
            transaccionActiva = false;
        }

        public void Dispose()
        {
            if (transaccionActiva) _transaction.Commit();
            _connection.Close();
            _transaction.Dispose();
            _connection.Dispose();
        }

        public IDbConnection GetConnection()
        {
            return _connection;
        }

        public IDbTransaction GetTransaction()
        {
            return _transaction;
        }

    }
}
