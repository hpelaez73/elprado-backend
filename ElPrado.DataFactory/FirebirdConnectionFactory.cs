using Dapper;
using ElPrado.DataFactory.Interfaces;
using FirebirdSql.Data.FirebirdClient;
using Microsoft.Extensions.Configuration;
using System.Data;

namespace ElPrado.DataFactory
{
    public class FirebirdConnectionFactory : IDbConnectionFactory
    {
        private readonly string _connectionString;

        public FirebirdConnectionFactory(IConfiguration config)
        {
            string configuredConnectionString = config.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Falta configurar ConnectionStrings:DefaultConnection.");

            var connectionStringBuilder = new FbConnectionStringBuilder(configuredConnectionString);
            string firebirdUser = Environment.GetEnvironmentVariable("FIREBIRD_USER")
                ?? throw new InvalidOperationException("Falta configurar la variable de entorno FIREBIRD_USER.");
            string firebirdPassword = Environment.GetEnvironmentVariable("FIREBIRD_PASSWORD")
                ?? throw new InvalidOperationException("Falta configurar la variable de entorno FIREBIRD_PASSWORD.");

            if (string.IsNullOrWhiteSpace(firebirdUser) || string.IsNullOrWhiteSpace(firebirdPassword))
                throw new InvalidOperationException("FIREBIRD_USER y FIREBIRD_PASSWORD deben tener valores no vacíos.");

            connectionStringBuilder.UserID = firebirdUser;
            connectionStringBuilder.Password = firebirdPassword;

            _connectionString = connectionStringBuilder.ToString();
        }

        public IDbConnection Create()
        {
            DefaultTypeMap.MatchNamesWithUnderscores = true;

            var conn = new FbConnection(_connectionString);
            conn.Open();
            return conn;
        }
    }
}
