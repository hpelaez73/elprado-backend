// Ronda 3 (M55A-19 a M55A-26). Ejecutar desde la raíz del repositorio.
// Los eventos de DB_HISTORIAL_BLOQUEOS son inmutables: cada corrida usa UUID nuevos y los deja como evidencia.
using System.Diagnostics;
using FirebirdSql.Data.FirebirdClient;

const string EmbeddedClient = @"C:\Program Files\Firebird\Firebird_3_0\fbclient.dll";
string[] aliases = { "MIG_DEV", "MIG_PROD_A", "MIG_PROD_B" };
var issued = new HashSet<string>();

Console.OutputEncoding = new System.Text.UTF8Encoding(false);
if (args.Length > 0 && args[0] == "worker") return await Worker(args[1], args[2], args[3], args[4]);

foreach (var alias in aliases)
{
    await using var c = await Open(alias);
    Require(await Count(c, "SELECT COUNT(*) FROM DB_CONFIGURACIONES WHERE COD_CONFIGURACION = 1 AND ESTADO_BASELINE = 'INICIALIZADA'") == 1, $"{alias}: baseline no inicializada.");
    Require((await Lock(c)).StartsWith("LIBRE|"), $"{alias}: el bloqueo no está libre.");
}

var cases = new (string Id, Func<Task> Run)[]
{
    ("M55A-19", M19), ("M55A-20", M20), ("M55A-21", M21), ("M55A-22", M22),
    ("M55A-23", M23), ("M55A-24", M24), ("M55A-25", M25), ("M55A-26", M26)
};
var failures = 0;
foreach (var (id, run) in cases)
{
    if (args.Length > 0 && !args.Contains(id)) continue;
    try { await run(); Console.WriteLine($"{id} PASS"); }
    catch (Exception ex) { failures++; Console.WriteLine($"{id} FAIL: {ex.GetType().Name}: {ex.Message}"); }
    await ReleaseOwn();
}
return failures == 0 ? 0 : 1;

async Task M19()
{
    foreach (var mode in new[] { "SNAPSHOT_NOWAIT", "SNAPSHOT_WAIT", "READCOMMITTED_WAIT" })
    {
        string a = NewId(), b = NewId();
        var winner = await Race(mode, "acquire", a, b, "-", "EX_MIG_BLOQUEO_ACTIVO");
        await using var c = await Open("MIG_DEV");
        Require((await Lock(c)).StartsWith($"OCUPADO|{winner}|"), "el propietario no es el ganador.");
        Require(await Count(c, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS WHERE ID_OPERACION_NUEVA IN (@a, @b)", ("@a", a), ("@b", b)) == 1, "debe existir un único evento.");
        await Release(c, winner);
    }
}

async Task M20()
{
    // Muerte antes del commit: no queda nada. Muerte después del commit: el bloqueo persiste.
    foreach (var commit in new[] { false, true })
    {
        var id = NewId();
        using var p = new WorkerProcess("SNAPSHOT_NOWAIT", "acquire", id, "-");
        await p.Expect("READY"); p.Send("GO"); await p.Expect("CALL"); await p.Expect("OK");
        if (commit) { p.Send("COMMIT"); await p.Expect("COMMITTED"); }
        p.Kill();
        await using var c = await Open("MIG_DEV");
        // El servidor revierte la transacción huérfana al detectar la caída del socket.
        await Until(async () => await Count(c, "SELECT COUNT(*) FROM MON$ATTACHMENTS WHERE MON$REMOTE_PID = @p", ("@p", p.Id)) == 0, "la conexión muerta sigue activa.");
        await using var check = await Open("MIG_DEV");
        var state = await Lock(check);
        var events = await Count(check, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS WHERE ID_OPERACION_NUEVA = @a", ("@a", id));
        Console.WriteLine($"  proceso terminado {(commit ? "después" : "antes")} del commit: estado={state.Split('|')[0]}, eventos={events}");
        Require(commit ? state.StartsWith($"OCUPADO|{id}|") && events == 1 : state.StartsWith("LIBRE|") && events == 0, "estado durable inesperado.");
        if (!commit) continue;
        await Fails(() => Acquire(check, NewId()), "EX_MIG_BLOQUEO_ACTIVO");
        await Release(check, id);
    }
}

async Task M21()
{
    var id = NewId();
    await using var c = await Open("MIG_DEV");
    await Acquire(c, id);
    var before = await State("MIG_DEV");
    await Fails(() => Release(c, NewId()), "EX_MIG_BLOQUEO_IDENTIDAD");
    await Fails(() => Release(c, null), "EX_MIG_BLOQUEO_IDENTIDAD");
    Require(await State("MIG_DEV") == before, "la liberación ajena cambió bloqueo o historial.");
    await Release(c, id);
    await Fails(() => Release(c, id), "EX_MIG_BLOQUEO_IDENTIDAD");
}

async Task M22()
{
    string old = NewId(), next = NewId();
    await using var c = await Open("MIG_DEV");
    await Fails(() => Recover(c, null, old, next), "EX_MIG_BLOQUEO_IDENTIDAD"); // base libre
    await Acquire(c, old);
    var before = await State("MIG_DEV");
    await Fails(() => Recover(c, null, NewId(), next), "EX_MIG_BLOQUEO_IDENTIDAD");
    await Fails(() => Recover(c, null, old, old), "EX_MIG_RECUPERACION_INVALIDA");
    for (var i = 0; i < 6; i++)
        foreach (var bad in i < 2 ? new string?[] { null } : new[] { null, "", "   " })
        {
            var v = RecoverArgs(old, next); v[i] = bad;
            await Fails(() => Exec(c, null, RecoverSql, Bind(v)), "EX_MIG_RECUPERACION_INVALIDA");
        }
    Require(await State("MIG_DEV") == before, "una recuperación inválida dejó efectos.");

    await using (var tx = await c.BeginTransactionAsync())
    {
        await Recover(c, tx, old, next);
        Require(await CountTx(c, tx, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS WHERE TIPO_EVENTO = 'RECUPERACION' AND ID_OPERACION_NUEVA = @a", ("@a", next)) == 1, "la recuperación no registró evento en su transacción.");
        await tx.RollbackAsync();
    }
    Require(await State("MIG_DEV") == before, "el rollback de la recuperación dejó efectos.");

    await Recover(c, null, old, next);
    await using var check = await Open("MIG_DEV");
    Require((await Lock(check)).StartsWith($"OCUPADO|{next}|"), "la recuperación confirmada no cambió el propietario.");
    Require(await Count(check, @"SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS WHERE TIPO_EVENTO = 'RECUPERACION'
        AND ID_OPERACION_ANTERIOR = @a AND ID_OPERACION_NUEVA = @b AND PROPIETARIO_ANTERIOR = 'M55A' AND PROPIETARIO_NUEVO = 'M55A recuperador'
        AND AUTOR_RECUPERACION = 'M55A autor' AND MOTIVO = 'Prueba controlada' AND CHAR_LENGTH(EVIDENCIA) > 0", ("@a", old), ("@b", next)) == 1, "evento de recuperación incompleto.");
    await Fails(() => Release(check, old), "EX_MIG_BLOQUEO_IDENTIDAD");
    await Release(check, next);
}

async Task M23()
{
    foreach (var mode in new[] { "SNAPSHOT_NOWAIT", "SNAPSHOT_WAIT", "READCOMMITTED_WAIT" })
    {
        string old = NewId(), a = NewId(), b = NewId();
        await using (var c = await Open("MIG_DEV")) await Acquire(c, old);
        var winner = await Race(mode, "recover", a, b, old, "EX_MIG_BLOQUEO_IDENTIDAD");
        await using var check = await Open("MIG_DEV");
        Require((await Lock(check)).StartsWith($"OCUPADO|{winner}|"), "el propietario no es el ganador.");
        Require(await Count(check, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS WHERE TIPO_EVENTO = 'RECUPERACION' AND ID_OPERACION_ANTERIOR = @a", ("@a", old)) == 1, "debe existir una única recuperación.");
        await Release(check, winner);
    }
}

async Task M24()
{
    const string user = "M55A24_TECNICO";
    const string insert = "INSERT INTO DB_HISTORIAL_BLOQUEOS (TIPO_EVENTO, MOTIVO) VALUES ('LIBERACION', 'M55A-24 directo')";
    string[] procs = { "SPDB_ADQUIRIR_BLOQUEO_DEPLOY", "SPDB_LIBERAR_BLOQUEO_DEPLOY", "SPDB_RECUPERAR_BLOQUEO_DEPLOY" };
    const string privileges = "SELECT COUNT(*) FROM RDB$USER_PRIVILEGES";
    long initial;
    // Propietario/SYSDBA: el trigger rige también para él; el INSERT directo se observa y revierte.
    await using (var c = await Open("MIG_DEV"))
    {
        initial = await Count(c, privileges);
        Require(await Count(c, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS") > 0, "se requiere historial previo.");
        await Fails(() => Exec(c, null, "UPDATE DB_HISTORIAL_BLOQUEOS SET MOTIVO = 'x'"), "EX_MIG_HISTORIAL_INMUTABLE");
        await Fails(() => Exec(c, null, "DELETE FROM DB_HISTORIAL_BLOQUEOS"), "EX_MIG_HISTORIAL_INMUTABLE");
        await using var tx = await c.BeginTransactionAsync();
        Console.WriteLine("  SYSDBA INSERT directo: " + await Observe(() => Exec(c, tx, insert)));
        await tx.RollbackAsync();
    }

    async Task Admin(params string[] sql) { await using var c = await Open("MIG_DEV"); foreach (var s in sql) await Exec(c, null, s); }
    async Task Direct(string label, bool insertAllowed)
    {
        await using var c = await OpenEmbedded(user);
        Require(await Text(c, "SELECT TRIM(CURRENT_USER) FROM RDB$DATABASE") == user, "principal efectivo inesperado.");
        await using (var tx = await c.BeginTransactionAsync())
        {
            var r = await Observe(() => Exec(c, tx, insert));
            await tx.RollbackAsync();
            Console.WriteLine($"  {label}: INSERT directo en historial = {r}");
            Require((r == "PERMITIDO") == insertAllowed, "privilegio de INSERT inesperado.");
        }
        foreach (var sql in new[] { "UPDATE DB_HISTORIAL_BLOQUEOS SET MOTIVO = 'x'", "DELETE FROM DB_HISTORIAL_BLOQUEOS" })
            await Fails(() => Exec(c, null, sql), "no permission", "EX_MIG_HISTORIAL_INMUTABLE");
        if (!insertAllowed)
            await Fails(() => Exec(c, null, "UPDATE DB_BLOQUEO_DEPLOY SET PROPIETARIO_TECNICO = 'x'"), "no permission");
    }
    async Task<string> Cycle()
    {
        string old = NewId(), next = NewId();
        await using var c = await OpenEmbedded(user);
        return await Observe(async () => { await Acquire(c, old); await Recover(c, null, old, next); await Release(c, next); });
    }

    var grantExec = procs.Select(p => $"GRANT EXECUTE ON PROCEDURE {p} TO USER {user}").ToArray();
    var tables = new[] { "SELECT ON DB_CONFIGURACIONES", "SELECT, UPDATE ON DB_BLOQUEO_DEPLOY", "INSERT ON DB_HISTORIAL_BLOQUEOS",
        "USAGE ON EXCEPTION EX_MIG_BASELINE_PENDIENTE", "USAGE ON EXCEPTION EX_MIG_BLOQUEO_ACTIVO",
        "USAGE ON EXCEPTION EX_MIG_BLOQUEO_IDENTIDAD", "USAGE ON EXCEPTION EX_MIG_RECUPERACION_INVALIDA" };
    var toProcs = procs.SelectMany(p => tables.Select(t => (t, "PROCEDURE " + p))).ToArray();
    var toUser = tables.Select(t => (t, "USER " + user)).ToArray();
    try
    {
        await Direct("ordinario sin concesiones", false);
        await using (var c = await OpenEmbedded(user))
        {
            await Fails(() => Acquire(c, NewId()), "no permission");
            await Fails(() => Release(c, NewId()), "no permission");
            await Fails(() => Recover(c, null, NewId(), NewId()), "no permission");
        }
        await Admin(grantExec);
        Console.WriteLine("  técnico sólo EXECUTE: ciclo adquirir/recuperar/liberar = " + await Cycle());
        await ReleaseOwn();
        await Direct("técnico sólo EXECUTE", false);

        await Admin(toProcs.Select(g => $"GRANT {g.Item1} TO {g.Item2}").ToArray());
        var viaProcedures = await Cycle();
        Console.WriteLine("  técnico EXECUTE + tablas/excepciones concedidas a los procedimientos: ciclo = " + viaProcedures);
        await ReleaseOwn();
        Require(viaProcedures == "PERMITIDO", "el modelo por procedimiento no opera.");
        await Direct("técnico EXECUTE + concesiones a procedimientos", false);
        await Admin(toProcs.Select(g => $"REVOKE {g.Item1} FROM {g.Item2}").ToArray());

        await Admin(toUser.Select(g => $"GRANT {g.Item1} TO {g.Item2}").ToArray());
        Console.WriteLine("  técnico EXECUTE + tablas/excepciones concedidas al usuario: ciclo = " + await Cycle());
        await ReleaseOwn();
        await Direct("técnico con tablas/excepciones concedidas al usuario", true);
    }
    finally
    {
        await Admin($"REVOKE ALL ON ALL FROM USER {user}");
        await Admin(procs.Select(p => $"REVOKE ALL ON ALL FROM PROCEDURE {p}").ToArray());
    }
    await using var end = await Open("MIG_DEV");
    var final = await Count(end, privileges);
    Require(final == initial, $"los privilegios no volvieron al estado inicial ({initial} -> {final}).");
}

async Task M25()
{
    const string table = "M55A25_ATOMICIDAD", obj = "M55A25_REFERENCIA";
    string id = NewId(), a = new('a', 64), b = new('b', 64);
    await using var c = await Open("MIG_DEV");
    await Acquire(c, id);
    await Exec(c, null, $"INSERT INTO DB_HASHES_OBJETOS (TIPO_OBJETO, NOMBRE_OBJETO, HASH_LOCAL, HASH_ACTUAL, VERSION_CANONICALIZACION) VALUES ('TABLE', '{obj}', '{a}', '{a}', 1)");
    var counts = $@"SELECT (SELECT COUNT(*) FROM RDB$RELATIONS WHERE RDB$RELATION_NAME = '{table}') || '|' ||
        (SELECT COUNT(*) FROM DB_AUDITORIA_CAMBIOS WHERE NOMBRE_OBJETO = '{table}') || '|' ||
        (SELECT COUNT(*) FROM DB_MIGRACIONES WHERE ID_OPERACION = '{id}') || '|' ||
        (SELECT COUNT(*) FROM DB_MIGRACIONES_OBJETOS WHERE NOMBRE_OBJETO = '{table}') || '|' ||
        (SELECT COUNT(*) FROM DB_MIGRACIONES_AUDITORIAS X JOIN DB_MIGRACIONES M ON M.COD_MIGRACION = X.COD_MIGRACION WHERE M.ID_OPERACION = '{id}') || '|' ||
        (SELECT COUNT(*) FROM DB_HASHES_OBJETOS WHERE NOMBRE_OBJETO = '{table}') || '|' ||
        (SELECT HASH_ACTUAL FROM DB_HASHES_OBJETOS WHERE NOMBRE_OBJETO = '{obj}') FROM RDB$DATABASE";
    var none = $"0|0|0|0|0|0|{a}"; var all = $"1|1|1|1|1|1|{b}";
    async Task Work(FbTransaction tx)
    {
        await Exec(c, tx, $"CREATE TABLE {table} (ID INTEGER)");
        await Exec(c, tx, $"INSERT INTO DB_MIGRACIONES (ID_OPERACION, COD_SCRIPT_OFICIAL, NOMBRE_SCRIPT_OFICIAL, ORIGEN) VALUES ('{id}', 955025, 'M55A-25.sql', 'TEST')");
        var migration = $"(SELECT COD_MIGRACION FROM DB_MIGRACIONES WHERE ID_OPERACION = '{id}')";
        await Exec(c, tx, $"INSERT INTO DB_MIGRACIONES_OBJETOS (COD_MIGRACION, ORDEN_EJECUCION, TIPO_OBJETO, NOMBRE_OBJETO, TIPO_CAMBIO, HASH_RESULTANTE) VALUES ({migration}, 1, 'TABLE', '{table}', 'ALTA', '{b}')");
        await Exec(c, tx, $"INSERT INTO DB_MIGRACIONES_AUDITORIAS (COD_MIGRACION, COD_AUDITORIA) SELECT {migration}, COD_AUDITORIA FROM DB_AUDITORIA_CAMBIOS WHERE NOMBRE_OBJETO = '{table}'");
        await Exec(c, tx, $"INSERT INTO DB_HASHES_OBJETOS (TIPO_OBJETO, NOMBRE_OBJETO, HASH_ACTUAL, VERSION_CANONICALIZACION) VALUES ('TABLE', '{table}', '{b}', 1)");
        await Exec(c, tx, $"UPDATE DB_HASHES_OBJETOS SET HASH_ACTUAL = '{b}' WHERE NOMBRE_OBJETO = '{obj}'");
        Require(await TextTx(c, tx, counts) == all, "la transacción no contenía todos los efectos esperados.");
    }
    async Task<string> Fresh() { await using var x = await Open("MIG_DEV"); return await Text(x, counts); }
    try
    {
        foreach (var error in new[] { false, true })
        {
            await using var tx = await c.BeginTransactionAsync();
            await Work(tx);
            if (error) await Fails(() => Exec(c, tx, $"INSERT INTO DB_MIGRACIONES (ID_OPERACION, COD_SCRIPT_OFICIAL, NOMBRE_SCRIPT_OFICIAL, ORIGEN) VALUES ('{id}', 955026, 'M55A-25b.sql', 'TEST')"), "UQ_DB_MIGRACIONES_OPERACION");
            await tx.RollbackAsync();
            Require(await Fresh() == none, "quedaron efectos parciales tras el rollback.");
            Require((await State("MIG_DEV")).StartsWith($"OCUPADO|{id}|"), "el bloqueo previo no persistió.");
        }
        Console.WriteLine("  rollback explícito y tras error: 0 efectos en DDL, auditoría, historial y hashes; bloqueo conservado");
        await using (var tx = await c.BeginTransactionAsync()) { await Work(tx); await tx.CommitAsync(); }
        Require(await Fresh() == all, "el control positivo no confirmó todos los efectos.");
        Console.WriteLine("  control positivo con commit: todos los efectos presentes");
    }
    finally
    {
        await using var x = await Open("MIG_DEV");
        await Exec(x, null, $"DELETE FROM DB_MIGRACIONES_AUDITORIAS WHERE COD_MIGRACION IN (SELECT COD_MIGRACION FROM DB_MIGRACIONES WHERE ID_OPERACION = '{id}')");
        await Exec(x, null, $"DELETE FROM DB_MIGRACIONES_OBJETOS WHERE NOMBRE_OBJETO = '{table}'");
        await Exec(x, null, $"DELETE FROM DB_MIGRACIONES WHERE ID_OPERACION = '{id}'");
        await Exec(x, null, $"DELETE FROM DB_HASHES_OBJETOS WHERE NOMBRE_OBJETO IN ('{table}', '{obj}')");
        if (await Count(x, $"SELECT COUNT(*) FROM RDB$RELATIONS WHERE RDB$RELATION_NAME = '{table}'") == 1)
        {
            await c.CloseAsync();
            await Exec(x, null, $"DROP TABLE {table}");
        }
        await Exec(x, null, $"DELETE FROM DB_AUDITORIA_CAMBIOS WHERE NOMBRE_OBJETO = '{table}'");
    }
}

async Task M26()
{
    var id = NewId();
    var open = new List<(string Alias, FbConnection C, FbTransaction Tx)>();
    try
    {
        // Las tres transacciones conviven sin confirmar: con NO WAIT cualquier interferencia fallaría.
        foreach (var alias in aliases)
        {
            var c = await Open(alias);
            var tx = await c.BeginTransactionAsync(Options("SNAPSHOT_NOWAIT"));
            open.Add((alias, c, tx));
            await Exec(c, tx, AcquireSql, ("@id", id), ("@owner", "M55A " + alias));
        }
        foreach (var x in open) await x.Tx.CommitAsync();
    }
    finally { foreach (var x in open) await x.C.DisposeAsync(); }
    for (var i = 0; i < aliases.Length; i++)
    {
        await using (var c = await Open(aliases[i])) await Release(c, id);
        for (var j = 0; j < aliases.Length; j++)
        {
            await using var c = await Open(aliases[j]);
            Require((await Lock(c)).StartsWith(j <= i ? "LIBRE|" : $"OCUPADO|{id}|M55A {aliases[j]}|"), $"liberar {aliases[i]} interfirió con {aliases[j]}.");
            Require(await Count(c, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS WHERE ID_OPERACION_NUEVA = @a OR ID_OPERACION_ANTERIOR = @a", ("@a", id)) == (j <= i ? 2 : 1), $"historial inesperado en {aliases[j]}.");
        }
    }
}

// Ambos rivales tienen transacción abierta y llamada emitida antes de que el ganador confirme.
async Task<string> Race(string mode, string action, string a, string b, string old, string conflict)
{
    using var pa = new WorkerProcess(mode, action, a, old);
    using var pb = new WorkerProcess(mode, action, b, old);
    await Task.WhenAll(pa.Expect("READY"), pb.Expect("READY"));
    pa.Send("GO"); pb.Send("GO");
    await Task.WhenAll(pa.Expect("CALL"), pb.Expect("CALL"));
    Task<string> ra = pa.Read(), rb = pb.Read();
    var overlap = "";
    if (mode.EndsWith("NOWAIT")) { await Task.WhenAll(ra, rb); overlap = "rival rechazado con el ganador sin confirmar"; }
    else
    {
        await Task.WhenAny(ra, rb); await Task.Delay(1000);
        Require(ra.IsCompleted != rb.IsCompleted, "con WAIT el rival debía quedar esperando.");
        overlap = "rival en espera >= 1 s con el ganador sin confirmar";
    }
    var aWins = ra.IsCompleted && (await ra) == "OK";
    var (win, lose, loseLine) = aWins ? (pa, pb, rb) : (pb, pa, ra);
    Require(await (aWins ? ra : rb) == "OK", "ningún rival obtuvo el bloqueo.");
    win.Send("COMMIT"); await win.Expect("COMMITTED");
    var result = await loseLine;
    Require(result.StartsWith("ERROR ") && (result.Contains(conflict) || result.Contains("ERROR 40001")), $"resultado inesperado del rival: {result}");
    await Task.WhenAll(win.Exit(), lose.Exit());
    Console.WriteLine($"  {mode}: {overlap}; {result}");
    return aWins ? a : b;
}

async Task<int> Worker(string mode, string action, string id, string old)
{
    await using var c = await Open("MIG_DEV");
    await using var tx = await c.BeginTransactionAsync(Options(mode));
    // La lectura fija el snapshot antes de la barrera.
    await TextTx(c, tx, "SELECT ESTADO FROM DB_BLOQUEO_DEPLOY");
    Console.WriteLine("READY"); Console.ReadLine();
    Console.WriteLine("CALL");
    try
    {
        if (action == "acquire") await Exec(c, tx, AcquireSql, ("@id", id), ("@owner", "M55A"));
        else await Recover(c, tx, old, id);
    }
    catch (FbException ex) { await tx.RollbackAsync(); Console.WriteLine("ERROR " + Describe(ex)); return 0; }
    Console.WriteLine("OK");
    if (Console.ReadLine() != "COMMIT") return 2;
    await tx.CommitAsync();
    Console.WriteLine("COMMITTED"); Console.ReadLine();
    return 0;
}

static FbTransactionOptions Options(string mode) => new()
{
    TransactionBehavior = FbTransactionBehavior.Write | mode switch
    {
        "SNAPSHOT_NOWAIT" => FbTransactionBehavior.Concurrency | FbTransactionBehavior.NoWait,
        "SNAPSHOT_WAIT" => FbTransactionBehavior.Concurrency | FbTransactionBehavior.Wait,
        "READCOMMITTED_WAIT" => FbTransactionBehavior.ReadCommitted | FbTransactionBehavior.RecVersion | FbTransactionBehavior.Wait,
        _ => throw new ArgumentException(mode)
    },
    WaitTimeout = mode.EndsWith("NOWAIT") ? null : TimeSpan.FromSeconds(20)
};

static string Env(string a, string b) => Environment.GetEnvironmentVariable(a) ?? Environment.GetEnvironmentVariable(b) ?? throw new InvalidOperationException($"Falta {a}.");
static string PathOf(string alias)
{
    if (alias is not ("MIG_DEV" or "MIG_PROD_A" or "MIG_PROD_B")) throw new InvalidOperationException("Destino no autorizado.");
    var path = Path.Combine(Directory.GetCurrentDirectory(), "database", alias + ".FDB");
    return File.Exists(path) ? path : throw new InvalidOperationException($"No existe {alias}; ejecutar desde la raíz del repositorio.");
}
static async Task<FbConnection> Open(string alias)
{
    var c = new FbConnection(new FbConnectionStringBuilder
    {
        DataSource = "localhost", Database = PathOf(alias), UserID = Env("FIREBIRD_USER", "FB_USER"),
        Password = Env("FIREBIRD_PASSWORD", "FB_PASSWORD"), Charset = "UTF8", Dialect = 3, Pooling = false
    }.ToString());
    await c.OpenAsync(); return c;
}
// Embebido: fija CURRENT_USER sin crear usuarios en la base de seguridad del servidor.
static async Task<FbConnection> OpenEmbedded(string user)
{
    var c = new FbConnection(new FbConnectionStringBuilder
    {
        ServerType = FbServerType.Embedded, ClientLibrary = EmbeddedClient, Database = PathOf("MIG_DEV"),
        UserID = user, Charset = "UTF8", Dialect = 3, Pooling = false
    }.ToString());
    await c.OpenAsync(); return c;
}

string NewId() { var id = Guid.NewGuid().ToString(); issued.Add(id); return id; }
async Task ReleaseOwn()
{
    foreach (var alias in aliases)
    {
        await using var c = await Open(alias);
        var parts = (await Lock(c)).Split('|');
        if (parts[0] == "OCUPADO" && issued.Contains(parts[1])) await Release(c, parts[1]);
    }
}
static Task Acquire(FbConnection c, string id) => Exec(c, null, AcquireSql, ("@id", id), ("@owner", "M55A"));
static Task Release(FbConnection c, string? id) => Exec(c, null, "EXECUTE PROCEDURE SPDB_LIBERAR_BLOQUEO_DEPLOY(@id)", ("@id", id));
static string?[] RecoverArgs(string? old, string? next) => new[] { old, next, "M55A recuperador", "M55A autor", "Prueba controlada", "Evidencia M55A" };
static (string, object?)[] Bind(string?[] v) => v.Select((x, i) => ("@p" + i, (object?)x)).ToArray();
static Task Recover(FbConnection c, FbTransaction? tx, string old, string next) => Exec(c, tx, RecoverSql, Bind(RecoverArgs(old, next)));
static async Task Exec(FbConnection c, FbTransaction? tx, string sql, params (string, object?)[] p) { await using var cmd = Command(c, tx, sql, p); await cmd.ExecuteNonQueryAsync(); }
static FbCommand Command(FbConnection c, FbTransaction? tx, string sql, (string, object?)[] p)
{
    var cmd = new FbCommand(sql, c, tx);
    foreach (var (n, v) in p) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
    return cmd;
}
static async Task<string> TextTx(FbConnection c, FbTransaction? tx, string sql, params (string, object?)[] p) { await using var cmd = Command(c, tx, sql, p); return Convert.ToString(await cmd.ExecuteScalarAsync()) ?? ""; }
static Task<string> Text(FbConnection c, string sql, params (string, object?)[] p) => TextTx(c, null, sql, p);
static async Task<long> CountTx(FbConnection c, FbTransaction? tx, string sql, params (string, object?)[] p) => long.Parse(await TextTx(c, tx, sql, p));
static Task<long> Count(FbConnection c, string sql, params (string, object?)[] p) => CountTx(c, null, sql, p);
static Task<string> Lock(FbConnection c) => Text(c, "SELECT TRIM(ESTADO) || '|' || COALESCE(ID_OPERACION, '') || '|' || COALESCE(PROPIETARIO_TECNICO, '') || '|' || COALESCE(FECHA_ADQUISICION_UTC, '') || '|' || COALESCE(FECHA_LIBERACION_UTC, '') FROM DB_BLOQUEO_DEPLOY WHERE COD_BLOQUEO = 1");
static async Task<string> State(string alias) { await using var c = await Open(alias); return await Lock(c) + "#" + await Count(c, "SELECT COUNT(*) FROM DB_HISTORIAL_BLOQUEOS"); }
static string Describe(FbException ex) => $"{ex.SQLSTATE} {ex.Message.ReplaceLineEndings(" / ")}";
static async Task<string> Observe(Func<Task> action) { try { await action(); return "PERMITIDO"; } catch (FbException ex) { return "RECHAZADO " + Describe(ex); } }
static async Task Fails(Func<Task> action, params string[] expected)
{
    var r = await Observe(action);
    Require(r != "PERMITIDO" && expected.Any(x => r.Contains(x, StringComparison.OrdinalIgnoreCase)), $"se esperaba {string.Join(" o ", expected)}; se obtuvo {r}");
}
static async Task Until(Func<Task<bool>> condition, string message)
{
    var clock = Stopwatch.StartNew();
    while (!await condition()) { Require(clock.Elapsed.TotalSeconds < 30, message); await Task.Delay(200); }
}
static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

partial class Program
{
    const string AcquireSql = "EXECUTE PROCEDURE SPDB_ADQUIRIR_BLOQUEO_DEPLOY(@id, @owner)";
    const string RecoverSql = "EXECUTE PROCEDURE SPDB_RECUPERAR_BLOQUEO_DEPLOY(@p0, @p1, @p2, @p3, @p4, @p5)";
}

sealed class WorkerProcess : IDisposable
{
    readonly Process process;
    public int Id => process.Id;
    public WorkerProcess(string mode, string action, string id, string old) =>
        process = Process.Start(new ProcessStartInfo("dotnet", $"\"{typeof(WorkerProcess).Assembly.Location}\" worker {mode} {action} {id} {old}")
        { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true })!;
    public void Send(string line) { process.StandardInput.WriteLine(line); process.StandardInput.Flush(); }
    public async Task<string> Read() => await process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(30)) ?? throw new InvalidOperationException("El proceso rival terminó sin responder.");
    public async Task Expect(string line) { var r = await Read(); if (r != line) throw new InvalidOperationException($"Se esperaba {line}; se obtuvo {r}"); }
    public void Kill() { process.Kill(); process.WaitForExit(); }
    public async Task Exit() { process.StandardInput.Close(); await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30)); }
    public void Dispose() { if (!process.HasExited) Kill(); process.Dispose(); }
}
