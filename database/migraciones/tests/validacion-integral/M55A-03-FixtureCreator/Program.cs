using FirebirdSql.Data.FirebirdClient;

if (args.Length != 1)
{
    throw new ArgumentException("Uso: M55A-03-FixtureCreator <ruta-fdb>");
}

var databasePath = Path.GetFullPath(args[0]);
var databaseRoot = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "database"));
if (!databasePath.StartsWith(databaseRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException("El fixture debe estar bajo database/.");
}
if (File.Exists(databasePath))
{
    throw new InvalidOperationException("El fixture ya existe; no se sobrescribe.");
}

var user = Environment.GetEnvironmentVariable("FIREBIRD_USER") ?? Environment.GetEnvironmentVariable("FB_USER");
var password = Environment.GetEnvironmentVariable("FIREBIRD_PASSWORD") ?? Environment.GetEnvironmentVariable("FB_PASSWORD");
if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(password))
{
    throw new InvalidOperationException("Faltan credenciales Firebird externas.");
}

var connection = new FbConnectionStringBuilder
{
    DataSource = "localhost",
    Database = databasePath,
    UserID = user,
    Password = password,
    Charset = "ISO8859_1",
    Dialect = 3,
    Pooling = false
};

FbConnection.CreateDatabase(connection.ToString(), 4096, true, false);
Console.WriteLine("Fixture creado.");
