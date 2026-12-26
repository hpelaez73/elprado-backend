using System.Data;
using System.Diagnostics;
using System.Text.Json;
using FirebirdSql.Data.FirebirdClient;

if (args.Length > 0 && args[0] == "worker")
{
    await RunWorker(args[1], args[2], args[3], args[4], args[5]);
    return;
}

var root = Directory.GetCurrentDirectory();
var databases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["MIG_DEV"] = Path.Combine(root, "database", "MIG_DEV.FDB"),
    ["MIG_PROD_A"] = Path.Combine(root, "database", "MIG_PROD_A.FDB"),
    ["MIG_PROD_B"] = Path.Combine(root, "database", "MIG_PROD_B.FDB")
};
foreach (var (alias, path) in databases)
{
    if (!File.Exists(path)) throw new InvalidOperationException($"No existe la base autorizada {alias}.");
}

var user = Environment.GetEnvironmentVariable("FIREBIRD_USER") ?? Environment.GetEnvironmentVariable("FB_USER");
var password = Environment.GetEnvironmentVariable("FIREBIRD_PASSWORD") ?? Environment.GetEnvironmentVariable("FB_PASSWORD");
if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(password))
    throw new InvalidOperationException("Faltan credenciales Firebird externas.");

string Connection(string alias) => new FbConnectionStringBuilder
{
    DataSource = "localhost", Database = databases[alias], UserID = user, Password = password,
    Charset = "UTF8", Dialect = 3, Pooling = false, ConnectionTimeout = 15
}.ToString();

await AssertBaseline(Connection("MIG_DEV"));
await M19(Connection("MIG_DEV"));
await M20(Connection("MIG_DEV"));
await M21(Connection("MIG_DEV"));
await M22(Connection("MIG_DEV"));
await M23(Connection("MIG_DEV"));
await M25(Connection("MIG_DEV"));
await M26(databases.Keys.ToDictionary(x => x, Connection));
Console.WriteLine("M55A-19,20,21,22,23,25,26 PASS");

static async Task AssertBaseline(string connectionString)
{
    await using var connection = new FbConnection(connectionString);
    await connection.OpenAsync();
    if (await Scalar<int>(connection, null, "SELECT COUNT(*) FROM DB_CONFIGURACIONES WHERE COD_CONFIGURACION = 1 AND ESTADO_BASELINE = 'INICIALIZADA'") != 1)
        throw new InvalidOperationException("MIG_DEV no tiene baseline INICIALIZADA.");
    await EnsureFree(connection);
}

static async Task M19(string connectionString)
{
    const string first = "19000000-0000-0000-0000-000000000001";
    const string second = "19000000-0000-0000-0000-000000000002";
    var results = await Race("acquire", connectionString, first, second);
    Require(results.Count(x => x.Ok) == 1 && results.Count(x => !x.Ok) == 1, "M55A-19 requiere un ganador y un conflicto.");
    await using var connection = new FbConnection(connectionString); await connection.OpenAsync();
    var owner = await Scalar<string>(connection, null, "SELECT TRIM(ID_OPERACION) FROM DB_BLOQUEO_DEPLOY WHERE COD_BLOQUEO = 1");
    Require(new[] { first, second }.Contains(owner), "M55A-19 no dejó propietario esperado.");
    Require(await Scalar<int>(connection, null, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS WHERE TIPO_EVENTO = 'ADQUISICION' AND ID_OPERACION_NUEVA IN (@a, @b)", ("@a", first), ("@b", second)) == 1, "M55A-19 requiere un evento.");
    await Procedure(connection, "SPDB_LIBERAR_BLOQUEO_DEPLOY", ("@id", owner!));
    Console.WriteLine("M55A-19 PASS");
}

static async Task M20(string connectionString)
{
    const string id = "20000000-0000-0000-0000-000000000001";
    await using (var connection = new FbConnection(connectionString))
    {
        await connection.OpenAsync(); await Procedure(connection, "SPDB_ADQUIRIR_BLOQUEO_DEPLOY", ("@id", id), ("@owner", "M55A-20"));
    }
    await using var check = new FbConnection(connectionString); await check.OpenAsync();
    Require(await Scalar<string>(check, null, "SELECT TRIM(ID_OPERACION) FROM DB_BLOQUEO_DEPLOY WHERE COD_BLOQUEO = 1") == id, "M55A-20 no persistió al desconectar.");
    await Procedure(check, "SPDB_LIBERAR_BLOQUEO_DEPLOY", ("@id", id));
    Console.WriteLine("M55A-20 PASS");
}

static async Task M21(string connectionString)
{
    const string owner = "21000000-0000-0000-0000-000000000001";
    const string foreign = "21000000-0000-0000-0000-000000000002";
    await using var connection = new FbConnection(connectionString); await connection.OpenAsync();
    await Procedure(connection, "SPDB_ADQUIRIR_BLOQUEO_DEPLOY", ("@id", owner), ("@owner", "M55A-21"));
    var before = await Scalar<int>(connection, null, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS");
    await ExpectFailure(() => Procedure(connection, "SPDB_LIBERAR_BLOQUEO_DEPLOY", ("@id", foreign)));
    Require(await Scalar<string>(connection, null, "SELECT TRIM(ID_OPERACION) FROM DB_BLOQUEO_DEPLOY WHERE COD_BLOQUEO = 1") == owner, "M55A-21 cambió el propietario.");
    Require(await Scalar<int>(connection, null, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS") == before, "M55A-21 agregó historial.");
    await Procedure(connection, "SPDB_LIBERAR_BLOQUEO_DEPLOY", ("@id", owner));
    Console.WriteLine("M55A-21 PASS");
}

static async Task M22(string connectionString)
{
    const string oldId = "22000000-0000-0000-0000-000000000001";
    const string newId = "22000000-0000-0000-0000-000000000002";
    await using var connection = new FbConnection(connectionString); await connection.OpenAsync();
    await Procedure(connection, "SPDB_ADQUIRIR_BLOQUEO_DEPLOY", ("@id", oldId), ("@owner", "M55A-22 anterior"));
    var before = await Scalar<int>(connection, null, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS");
    await ExpectFailure(() => Recover(connection, oldId, newId, null));
    Require(await Scalar<int>(connection, null, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS") == before, "M55A-22 inválida agregó historial.");
    await using (var tx = connection.BeginTransaction())
    {
        await Recover(connection, oldId, newId, tx); tx.Rollback();
    }
    Require(await Scalar<string>(connection, null, "SELECT TRIM(ID_OPERACION) FROM DB_BLOQUEO_DEPLOY WHERE COD_BLOQUEO = 1") == oldId, "M55A-22 rollback no revirtió propietario.");
    await Recover(connection, oldId, newId, null);
    Require(await Scalar<string>(connection, null, "SELECT TRIM(ID_OPERACION) FROM DB_BLOQUEO_DEPLOY WHERE COD_BLOQUEO = 1") == newId, "M55A-22 no confirmó recuperación.");
    await Procedure(connection, "SPDB_LIBERAR_BLOQUEO_DEPLOY", ("@id", newId));
    Console.WriteLine("M55A-22 PASS");
}

static async Task M23(string connectionString)
{
    const string oldId = "23000000-0000-0000-0000-000000000001";
    const string first = "23000000-0000-0000-0000-000000000002";
    const string second = "23000000-0000-0000-0000-000000000003";
    await using (var connection = new FbConnection(connectionString)) { await connection.OpenAsync(); await Procedure(connection, "SPDB_ADQUIRIR_BLOQUEO_DEPLOY", ("@id", oldId), ("@owner", "M55A-23 anterior")); }
    var results = await Race("recover", connectionString, first, second, oldId);
    Require(results.Count(x => x.Ok) == 1 && results.Count(x => !x.Ok) == 1, "M55A-23 requiere una recuperación confirmada.");
    await using var check = new FbConnection(connectionString); await check.OpenAsync();
    var owner = await Scalar<string>(check, null, "SELECT TRIM(ID_OPERACION) FROM DB_BLOQUEO_DEPLOY WHERE COD_BLOQUEO = 1");
    Require(new[] { first, second }.Contains(owner), "M55A-23 no dejó nuevo propietario.");
    Require(await Scalar<int>(check, null, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS WHERE TIPO_EVENTO = 'RECUPERACION' AND ID_OPERACION_NUEVA IN (@a, @b)", ("@a", first), ("@b", second)) == 1, "M55A-23 requiere exactamente un evento.");
    await Procedure(check, "SPDB_LIBERAR_BLOQUEO_DEPLOY", ("@id", owner!));
    Console.WriteLine("M55A-23 PASS");
}

static async Task M25(string connectionString)
{
    const string table = "M55A25_ATOMICIDAD";
    await using var connection = new FbConnection(connectionString); await connection.OpenAsync();
    var auditBefore = await Scalar<int>(connection, null, "SELECT COUNT(*) FROM DB_AUDITORIA_CAMBIOS WHERE NOMBRE_OBJETO = @n", ("@n", table));
    using (var tx = connection.BeginTransaction())
    {
        await Execute(connection, tx, $"CREATE TABLE {table} (ID INTEGER)");
        await ProcedureWithTransaction(connection, "SPDB_ADQUIRIR_BLOQUEO_DEPLOY", tx, ("@id", "25000000-0000-0000-0000-000000000001"), ("@owner", "M55A-25"));
        tx.Rollback();
    }
    await using var check = new FbConnection(connectionString); await check.OpenAsync();
    Require(await Scalar<int>(check, null, "SELECT COUNT(*) FROM RDB$RELATIONS WHERE RDB$RELATION_NAME = @n", ("@n", table)) == 0, "M55A-25 dejó DDL.");
    Require(await Scalar<int>(check, null, "SELECT COUNT(*) FROM DB_AUDITORIA_CAMBIOS WHERE NOMBRE_OBJETO = @n", ("@n", table)) == auditBefore, "M55A-25 dejó auditoría.");
    Require(await Scalar<int>(check, null, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS WHERE ID_OPERACION_NUEVA = @id", ("@id", "25000000-0000-0000-0000-000000000001")) == 0, "M55A-25 dejó historial.");
    Require(await Scalar<string>(check, null, "SELECT TRIM(ESTADO) FROM DB_BLOQUEO_DEPLOY WHERE COD_BLOQUEO = 1") == "LIBRE", "M55A-25 dejó bloqueo.");
    Console.WriteLine("M55A-25 PASS");
}

static async Task M26(Dictionary<string, string> connections)
{
    const string id = "26000000-0000-0000-0000-000000000001";
    foreach (var (alias, cs) in connections)
    {
        await using var connection = new FbConnection(cs); await connection.OpenAsync();
        await Procedure(connection, "SPDB_ADQUIRIR_BLOQUEO_DEPLOY", ("@id", id), ("@owner", "M55A-26 " + alias));
    }
    foreach (var cs in connections.Values)
    {
        await using var connection = new FbConnection(cs); await connection.OpenAsync();
        Require(await Scalar<string>(connection, null, "SELECT TRIM(ID_OPERACION) FROM DB_BLOQUEO_DEPLOY WHERE COD_BLOQUEO = 1") == id, "M55A-26 perdió independencia.");
        await Procedure(connection, "SPDB_LIBERAR_BLOQUEO_DEPLOY", ("@id", id));
    }
    Console.WriteLine("M55A-26 PASS");
}

static async Task<List<WorkerResult>> Race(string mode, string connectionString, string first, string second, string? old = null)
{
    var name = "M55A_" + Guid.NewGuid().ToString("N");
    var resultA = Path.Combine(Path.GetTempPath(), name + "_a.json"); var resultB = Path.Combine(Path.GetTempPath(), name + "_b.json");
    var assembly = System.Reflection.Assembly.GetExecutingAssembly().Location;
    Process Launch(string id, string output) => Process.Start(new ProcessStartInfo("dotnet", $"\"{assembly}\" worker {mode} {name} {id} {old ?? "-"} \"{output}\"") { UseShellExecute = false })!;
    using var a = Launch(first, resultA); using var b = Launch(second, resultB);
    var readyA = Path.Combine(Path.GetTempPath(), name + "_ready_" + first);
    var readyB = Path.Combine(Path.GetTempPath(), name + "_ready_" + second);
    var start = Path.Combine(Path.GetTempPath(), name + "_start");
    var release = Path.Combine(Path.GetTempPath(), name + "_release");
    try
    {
        await WaitForFiles(new[] { readyA, readyB }, 15);
        await File.WriteAllTextAsync(start, "go");
        await Task.Delay(1200);
        await File.WriteAllTextAsync(release, "go");
        await Task.WhenAll(a.WaitForExitAsync(), b.WaitForExitAsync());
        return new[] { resultA, resultB }.Select(path => JsonSerializer.Deserialize<WorkerResult>(File.ReadAllText(path))!).ToList();
    }
    finally
    {
        foreach (var path in new[] { resultA, resultB, readyA, readyB, start, release })
            if (File.Exists(path)) File.Delete(path);
    }
}

static async Task RunWorker(string mode, string name, string id, string old, string output)
{
    var user = Environment.GetEnvironmentVariable("FIREBIRD_USER") ?? Environment.GetEnvironmentVariable("FB_USER");
    var password = Environment.GetEnvironmentVariable("FIREBIRD_PASSWORD") ?? Environment.GetEnvironmentVariable("FB_PASSWORD");
    var cs = new FbConnectionStringBuilder { DataSource = "localhost", Database = Path.Combine(Directory.GetCurrentDirectory(), "database", "MIG_DEV.FDB"), UserID = user, Password = password, Charset = "UTF8", Dialect = 3, Pooling = false }.ToString();
    var ready = Path.Combine(Path.GetTempPath(), name + "_ready_" + id);
    var start = Path.Combine(Path.GetTempPath(), name + "_start");
    var release = Path.Combine(Path.GetTempPath(), name + "_release");
    var result = new WorkerResult(id, false, DateTime.UtcNow, null);
    try
    {
        await using var connection = new FbConnection(cs); await connection.OpenAsync(); using var tx = connection.BeginTransaction(IsolationLevel.Serializable);
        await File.WriteAllTextAsync(ready, "ready");
        await WaitForFiles(new[] { start }, 15);
        if (mode == "acquire") await ProcedureWithTransaction(connection, "SPDB_ADQUIRIR_BLOQUEO_DEPLOY", tx, ("@id", id), ("@owner", "M55A-19 " + id));
        else await Recover(connection, old, id, tx);
        result = result with { Ok = true };
        await WaitForFiles(new[] { release }, 15); tx.Commit();
    }
    catch (Exception ex) { result = result with { Error = ex.GetType().Name }; }
    await File.WriteAllTextAsync(output, JsonSerializer.Serialize(result));
}

static async Task Recover(FbConnection connection, string old, string next, FbTransaction? tx) =>
    await ProcedureWithTransaction(connection, "SPDB_RECUPERAR_BLOQUEO_DEPLOY", tx, ("@old", old), ("@new", next), ("@owner", "M55A recuperación"), ("@author", "M55A"), ("@reason", "Prueba controlada"), ("@evidence", "Evidencia M55A reversible"));

static async Task Procedure(FbConnection c, string name, params (string, object?)[] p) => await ProcedureWithTransaction(c, name, null, p);
static async Task ProcedureWithTransaction(FbConnection c, string name, FbTransaction? tx, params (string, object?)[] p)
{
    var names = name == "SPDB_RECUPERAR_BLOQUEO_DEPLOY" ? "@old,@new,@owner,@author,@reason,@evidence" : name == "SPDB_ADQUIRIR_BLOQUEO_DEPLOY" ? "@id,@owner" : "@id";
    await Execute(c, tx, $"EXECUTE PROCEDURE {name}({names})", p);
    if (tx is null) { } else { }
}
static async Task Execute(FbConnection c, FbTransaction? tx, string sql, params (string, object?)[] p)
{
    await using var cmd = new FbCommand(sql, c, tx) { CommandTimeout = 15 };
    foreach (var (n, v) in p) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
    await cmd.ExecuteNonQueryAsync();
    if (tx is null) { }
}
static async Task<T> Scalar<T>(FbConnection c, FbTransaction? tx, string sql, params (string, object?)[] p)
{
    await using var cmd = new FbCommand(sql, c, tx); foreach (var (n, v) in p) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
    var value = await cmd.ExecuteScalarAsync(); return (T)Convert.ChangeType(value!, typeof(T));
}
static async Task EnsureFree(FbConnection c)
{
    var state = await Scalar<string>(c, null, "SELECT TRIM(ESTADO) FROM DB_BLOQUEO_DEPLOY WHERE COD_BLOQUEO = 1");
    if (state != "LIBRE") throw new InvalidOperationException("La base no está libre antes de Ronda 3.");
}
static async Task ExpectFailure(Func<Task> action) { try { await action(); } catch (FbException) { return; } throw new InvalidOperationException("La operación debía ser rechazada."); }
static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
static async Task WaitForFiles(IEnumerable<string> paths, int seconds)
{
    var deadline = DateTime.UtcNow.AddSeconds(seconds);
    while (paths.Any(path => !File.Exists(path)))
    {
        if (DateTime.UtcNow >= deadline) throw new TimeoutException("La barrera externa excedió el tiempo de espera.");
        await Task.Delay(25);
    }
}
record WorkerResult(string Id, bool Ok, DateTime StartedUtc, string? Error);
