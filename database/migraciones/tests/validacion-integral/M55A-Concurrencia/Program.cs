// H14: una publicación confirmada no puede cambiar por una transacción simultánea.
// Confirma datos que no pueden borrarse: usar sólo una base central auxiliar nueva (AUX_*).
// Ejecutar desde la raíz del repositorio: dotnet run --project <este proyecto> -- AUX_NOMBRE
using System.Text;
using FirebirdSql.Data.FirebirdClient;

Console.OutputEncoding = new UTF8Encoding(false);
if (args.Length != 1 || !System.Text.RegularExpressions.Regex.IsMatch(args[0], "^AUX_[A-Za-z0-9_-]+$")) throw new ArgumentException("Indique una base auxiliar AUX_*.");
var path = Path.Combine(Directory.GetCurrentDirectory(), "database", args[0] + ".FDB");
if (!File.Exists(path)) throw new InvalidOperationException("No existe la base; ejecutar desde la raíz del repositorio.");
var connectionString = new FbConnectionStringBuilder
{
    DataSource = "localhost", Database = path, Charset = "UTF8", Dialect = 3, Pooling = false,
    UserID = Environment.GetEnvironmentVariable("FIREBIRD_USER"), Password = Environment.GetEnvironmentVariable("FIREBIRD_PASSWORD"),
}.ToString();

const FbTransactionBehavior Write = FbTransactionBehavior.Write;
var modes = new (string Name, FbTransactionBehavior Options)[]
{
    ("SNAPSHOT NO WAIT", Write | FbTransactionBehavior.Concurrency | FbTransactionBehavior.NoWait),
    ("SNAPSHOT WAIT", Write | FbTransactionBehavior.Concurrency | FbTransactionBehavior.Wait),
    ("READ COMMITTED NO WAIT", Write | FbTransactionBehavior.ReadCommitted | FbTransactionBehavior.RecVersion | FbTransactionBehavior.NoWait),
    ("READ COMMITTED WAIT", Write | FbTransactionBehavior.ReadCommitted | FbTransactionBehavior.RecVersion | FbTransactionBehavior.Wait),
    ("READ COMMITTED NO RECORD_VERSION WAIT", Write | FbTransactionBehavior.ReadCommitted | FbTransactionBehavior.NoRecVersion | FbTransactionBehavior.Wait),
};
// {0}: script que se publica; {1}: otro script, sin publicar.
var writes = new (string Name, string Sql)[]
{
    ("alta de detalle", Detail("{0}", 2)),
    ("cambio de detalle", "UPDATE DB_SCRIPTS_MIGRACIONES_OBJETOS SET SQL_TEXT = 'cambiado' WHERE COD_SCRIPT = {0}"),
    ("borrado de detalle", "DELETE FROM DB_SCRIPTS_MIGRACIONES_OBJETOS WHERE COD_SCRIPT = {0}"),
    ("traslado hacia el script", "UPDATE DB_SCRIPTS_MIGRACIONES_OBJETOS SET COD_SCRIPT = {0}, ORDEN_EJECUCION = 3 WHERE COD_SCRIPT = {1}"),
    ("traslado desde el script", "UPDATE DB_SCRIPTS_MIGRACIONES_OBJETOS SET COD_SCRIPT = {1}, ORDEN_EJECUCION = 3 WHERE COD_SCRIPT = {0}"),
    ("cambio de cabecera", "UPDATE DB_SCRIPTS_MIGRACIONES SET DESCRIPCION = 'cambiada' WHERE COD_SCRIPT = {0}"),
};
int total = 0, failed = 0;
foreach (var mode in modes)
foreach (var write in writes)
{
    foreach (var (label, order) in new[] { ("publicación ya confirmada", Order.PublishedBefore), ("publicación en curso", Order.PublicationOpen), ("escritura en curso al publicar", Order.WriteOpen) })
    {
        var name = $"{mode.Name} | {write.Name} | {label}";
        try { await Case(name, mode.Options, write.Sql, order); }
        catch (FbException ex) { failed++; Console.WriteLine($"NO CUMPLE {name}: error {ex.SQLSTATE}"); }
    }
}
Console.WriteLine($"{total - failed} de {total} casos cumplen.");
return failed == 0 ? 0 : 1;

// Lo que ve quien publica, justo antes de confirmar, debe ser lo que queda confirmado.
async Task Case(string label, FbTransactionBehavior options, string sql, Order order)
{
    total++;
    int target, other;
    await using (var setup = await Open(Write | FbTransactionBehavior.Concurrency | FbTransactionBehavior.Wait))
    {
        target = await Script(setup); other = await Script(setup);
        await setup.Tx.CommitAsync();
    }
    sql = string.Format(sql, target, other);
    var publish = $"INSERT INTO DB_PUBLICACIONES_MIGRACIONES (ID_OPERACION, COD_SCRIPT, COD_ENTORNO_ORIGEN, AUTOR_ID) VALUES ('{Guid.NewGuid()}', {target}, 1, 'M55A')";
    string writeResult, publishResult, published = "";
    await using (var writer = await Open(options))
    await using (var publisher = await Open(options))
    {
        // La instantánea del escritor es anterior a la publicación.
        await writer.Text("SELECT COUNT(*) FROM DB_PUBLICACIONES_MIGRACIONES");
        if (order == Order.WriteOpen)
        {
            writeResult = await Try(writer, sql);
            var pending = Task.Run(() => Try(publisher, publish));
            await Task.WhenAny(pending, Task.Delay(300));
            await writer.Tx.CommitAsync();
            publishResult = await pending;
            published = await Finish(publisher, publishResult, target);
        }
        else
        {
            publishResult = await Try(publisher, publish);
            if (order == Order.PublishedBefore)
            {
                published = await Finish(publisher, publishResult, target);
                writeResult = await Try(writer, sql);
            }
            else
            {
                var pending = Task.Run(() => Try(writer, sql));
                await Task.WhenAny(pending, Task.Delay(300));
                published = await Finish(publisher, publishResult, target);
                writeResult = await pending;
            }
            if (writeResult == "aceptada") await writer.Tx.CommitAsync(); else await writer.Tx.RollbackAsync();
        }
    }
    await using var check = await Open(Write | FbTransactionBehavior.Concurrency | FbTransactionBehavior.Wait);
    var final = await Content(check, target);
    var isPublished = await check.Text($"SELECT COUNT(*) FROM DB_PUBLICACIONES_MIGRACIONES WHERE COD_SCRIPT = {target}") == "1";
    // Sin espera ni conflicto previo, la primera operación siempre debe aceptarse: evita un PASS vacío.
    var first = order == Order.WriteOpen ? writeResult : publishResult;
    var ok = first == "aceptada" && isPublished == (publishResult == "aceptada")
        && (order == Order.WriteOpen || writeResult != "aceptada") && (!isPublished || final == published);
    if (!ok) failed++;
    Console.WriteLine($"{(ok ? "CUMPLE   " : "NO CUMPLE")} {label}: escritura {writeResult}, publicación {publishResult}");
}

async Task<string> Finish(Session publisher, string result, int script)
{
    if (result != "aceptada") { await publisher.Tx.RollbackAsync(); return ""; }
    var content = await Content(publisher, script);
    await publisher.Tx.CommitAsync();
    return content;
}
static async Task<string> Try(Session s, string sql)
{
    try { await s.Text(sql); return "aceptada"; }
    catch (FbException ex) { return $"rechazada {ex.SQLSTATE}{(ex.Message.Contains("EX_MIG_CONTENIDO_INMUTABLE") ? " EX_MIG_CONTENIDO_INMUTABLE" : "")}"; }
}
static Task<string> Content(Session s, int script) => s.Text($@"SELECT COALESCE(S.DESCRIPCION, '-') || '|' || COALESCE((SELECT LIST(X) FROM (SELECT O.COD_SCRIPT_OBJETO || ':' || O.ORDEN_EJECUCION || ':' || O.SQL_TEXT X
    FROM DB_SCRIPTS_MIGRACIONES_OBJETOS O WHERE O.COD_SCRIPT = {script} ORDER BY O.COD_SCRIPT_OBJETO)), 'sin detalles') FROM DB_SCRIPTS_MIGRACIONES S WHERE S.COD_SCRIPT = {script}");
static async Task<int> Script(Session s)
{
    var id = int.Parse(await s.Text($"INSERT INTO DB_SCRIPTS_MIGRACIONES (NOMBRE, COD_ENTORNO_ORIGEN, AUTOR_ID) VALUES ('{Guid.NewGuid()}', 1, 'M55A') RETURNING COD_SCRIPT"));
    await s.Text(Detail(id.ToString(), 1));
    return id;
}
// El objeto lleva el script para que un traslado no choque con las unicidades.
static string Detail(string script, int order) => $"INSERT INTO DB_SCRIPTS_MIGRACIONES_OBJETOS (COD_SCRIPT, ORDEN_EJECUCION, TIPO_OBJETO, NOMBRE_OBJETO, TIPO_CAMBIO, HASH_RESULTANTE, SQL_TEXT) VALUES ({script}, {order}, 'TABLE', 'T{script}_{order}', 'ALTA', '{new string('a', 64)}', 'original')";
async Task<Session> Open(FbTransactionBehavior options)
{
    var c = new FbConnection(connectionString); await c.OpenAsync();
    return new Session(c, await c.BeginTransactionAsync(new FbTransactionOptions
    {
        TransactionBehavior = options,
        // Un interbloqueo debe informarse como fallo, no detener la prueba.
        WaitTimeout = options.HasFlag(FbTransactionBehavior.Wait) ? TimeSpan.FromSeconds(3) : null,
    }));
}

enum Order { PublishedBefore, PublicationOpen, WriteOpen }
sealed record Session(FbConnection Connection, FbTransaction Tx) : IAsyncDisposable
{
    public async Task<string> Text(string sql)
    {
        await using var command = new FbCommand(sql, Connection, Tx);
        return Convert.ToString(await command.ExecuteScalarAsync()) ?? "";
    }
    public async ValueTask DisposeAsync() { await Tx.DisposeAsync(); await Connection.DisposeAsync(); }
}
