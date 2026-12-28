// Contrato de fechas en hora local de Argentina de ambos motores. Ejecutar desde la raíz del repositorio.
//   dotnet run --project <este proyecto> -- AUX_CENTRAL AUX_CLIENTE     bases nuevas, recién instaladas
//   dotnet run --project <este proyecto> -- comparar AUX_ORIGINAL AUX_RESTAURADA
// Confirma datos que no pueden borrarse: sólo admite bases AUX_*. Devuelve 0 PASS, 1 FAIL o 2 BLOQUEADA.
// Corre en la misma máquina que Firebird: no reemplaza la verificación del reloj contra una referencia externa.
using System.Text;
using System.Text.RegularExpressions;
using FirebirdSql.Data.FirebirdClient;

Console.OutputEncoding = new UTF8Encoding(false);
var compare = args.Length == 3 && args[0] == "comparar";
var names = compare ? args[1..] : args;
if (names.Length != 2 || !names.All(n => Regex.IsMatch(n, "^AUX_[A-Za-z0-9_-]+$"))) throw new ArgumentException("Indique dos bases auxiliares AUX_*.");
var failed = 0;

// Inventario del diseño: tabla.columna; '*' indica que tiene DEFAULT CURRENT_TIMESTAMP.
string[] centralDates =
{
    "DB_ENTORNOS.FECHA_ALTA*", "DB_SCRIPTS_MIGRACIONES.FECHA_CREACION*", "DB_PUBLICACIONES_MIGRACIONES.FECHA_CONFIRMACION*",
    "DB_RESOLUCIONES_CONFLICTO.FECHA_RESOLUCION*", "DB_CAMBIOS_OBJETOS_CLIENTES.FECHA_REGISTRO*", "DB_REGLAS_EXCLUSION.FECHA_ALTA*",
    "DB_HASHES_OBJETOS.FECHA_ACTUALIZACION*", "DB_ENTORNOS.FECHA_BAJA", "DB_PUBLICACIONES_MIGRACIONES.FECHA_CONSOLIDACION",
    "DB_ENTORNOS_MIGRACIONES.FECHA_APLICACION*", "DB_ENTORNOS_CAMBIOS_PEND.FECHA_DETECCION*"
};
string[] clientDates =
{
    "DB_AUDITORIA_CAMBIOS.FECHA_AUDITORIA*", "DB_HISTORIAL_BLOQUEOS.FECHA_EVENTO*", "DB_VERSIONES_OBJETOS.FECHA_REGISTRO*",
    "DB_OBJETOS_DESCARTADOS.FECHA_DESCARTE*", "DB_CONFIGURACIONES.FECHA_ACTUALIZACION*", "DB_HASHES_OBJETOS.FECHA_ACTUALIZACION*",
    "DB_BLOQUEO_DEPLOY.FECHA_ADQUISICION", "DB_BLOQUEO_DEPLOY.FECHA_LIBERACION", "DB_MIGRACIONES.FECHA_CONSOLIDACION",
    "DB_MIGRACIONES.FECHA_APLICACION*"
};

await using var first = await Open(names[0]);
await using var second = await Open(names[1]);
if (compare) await Compare();
else
{
    var zone = TimeZoneInfo.Local.Id;
    var skew = (await Date(first, "SELECT CURRENT_TIMESTAMP FROM RDB$DATABASE") - Argentina.Now).TotalSeconds;
    Console.WriteLine($"Zona del equipo: {zone}; diferencia entre el servidor Firebird y la hora de Argentina del equipo: {skew:F3} s");
    if (zone is not ("Argentina Standard Time" or "America/Argentina/Buenos_Aires" or "America/Buenos_Aires") || Math.Abs(skew) > 5)
    {
        Console.WriteLine("BLOQUEADA: la configuración del equipo no es la de Argentina.");
        return 2;
    }
    Conversions();
    if (await Catalog(first, "central", centralDates, "DM_FECHA")) await Section("central", () => Central(first));
    if (await Catalog(second, "cliente", clientDates, "DM_MIG_FECHA")) await Section("cliente", () => Client(second));
}
Console.WriteLine(failed == 0 ? "M55A-Fechas PASS" : $"M55A-Fechas FAIL ({failed} comprobaciones no cumplidas)");
return failed == 0 ? 0 : 1;

async Task<bool> Catalog(FbConnection c, string engine, string[] expected, string domain)
{
    var utc = await Rows(c, @"SELECT 'columna ' || TRIM(RDB$RELATION_NAME) || '.' || TRIM(RDB$FIELD_NAME) FROM RDB$RELATION_FIELDS WHERE TRIM(RDB$FIELD_NAME) SIMILAR TO '%!_UTC' ESCAPE '!'
        UNION ALL SELECT 'parámetro ' || TRIM(RDB$PROCEDURE_NAME) || '.' || TRIM(RDB$PARAMETER_NAME) FROM RDB$PROCEDURE_PARAMETERS WHERE TRIM(RDB$PARAMETER_NAME) SIMILAR TO '%!_UTC' ESCAPE '!'
        UNION ALL SELECT 'dominio ' || TRIM(RDB$FIELD_NAME) FROM RDB$FIELDS WHERE TRIM(RDB$FIELD_NAME) SIMILAR TO '%!_UTC' ESCAPE '!'");
    Check($"{engine}: el catálogo no conserva nombres _UTC{(utc.Count > 0 ? $" ({utc.Count}: {string.Join(", ", utc)})" : "")}", utc.Count == 0);
    var actual = await Rows(c, $@"SELECT TRIM(R.RDB$RELATION_NAME) || '.' || TRIM(R.RDB$FIELD_NAME) || TRIM(IIF(UPPER(R.RDB$DEFAULT_SOURCE) CONTAINING 'CURRENT_TIMESTAMP', '*', ''))
        FROM RDB$RELATION_FIELDS R JOIN RDB$FIELDS F ON F.RDB$FIELD_NAME = R.RDB$FIELD_SOURCE
        WHERE F.RDB$FIELD_TYPE = 35 AND R.RDB$FIELD_SOURCE = '{domain}'");
    var same = actual.ToHashSet().SetEquals(expected);
    Check($"{engine}: {expected.Length} fechas con el dominio {domain} y sus valores predeterminados", same);
    return utc.Count == 0 && same;
}

void Conversions()
{
    var instant = new DateTimeOffset(2026, 12, 27, 18, 40, 0, TimeSpan.Zero);
    Check(".NET: 18:40 UTC se escribe como 15:40", Argentina.ToLocal(instant) == new DateTime(2026, 12, 27, 15, 40, 0));
    Check(".NET: DateTimeOffset con otro desplazamiento da la misma hora", Argentina.ToLocal(instant.ToOffset(TimeSpan.FromHours(5))) == Argentina.ToLocal(instant));
    foreach (var kind in new[] { DateTimeKind.Local, DateTimeKind.Unspecified })
    {
        var rejected = false;
        try { Argentina.ToLocal(DateTime.SpecifyKind(instant.UtcDateTime, kind)); } catch (ArgumentException) { rejected = true; }
        Check($".NET: rechaza DateTime {kind} antes de enviarlo", rejected);
    }
}

async Task Central(FbConnection c)
{
    string a = new('a', 64), b = new('b', 64), d = new('d', 64);
    var env = "";
    await Generated("central ENTORNOS.FECHA_ALTA", () => Date(c, "INSERT INTO DB_ENTORNOS (NOMBRE) VALUES ('AUX_FECHAS') RETURNING FECHA_ALTA"));
    env = await Text(c, "SELECT COD_ENTORNO FROM DB_ENTORNOS WHERE NOMBRE = 'AUX_FECHAS'");
    await Generated("central ENTORNOS.FECHA_BAJA informada por quien da la baja", () => Date(c, $"UPDATE DB_ENTORNOS SET ACTIVO = 0, FECHA_BAJA = CURRENT_TIMESTAMP WHERE COD_ENTORNO = {env} RETURNING FECHA_BAJA"));
    var script = "";
    await Generated("central SCRIPTS.FECHA_CREACION", async () =>
    {
        script = await Script(c, "ALTA", null, a, env);
        return await Date(c, $"SELECT FECHA_CREACION FROM DB_SCRIPTS_MIGRACIONES WHERE COD_SCRIPT = {script}");
    });
    await Generated("central PUBLICACIONES.FECHA_CONFIRMACION", () => Publish(c, script, env));
    await Generated("central PUBLICACIONES.FECHA_CONSOLIDACION informada por quien consolida", () =>
        Date(c, $"UPDATE DB_PUBLICACIONES_MIGRACIONES SET ESTADO_CONSOLIDACION = 'CONSOLIDADA', FECHA_CONSOLIDACION = CURRENT_TIMESTAMP WHERE COD_SCRIPT = {script} RETURNING FECHA_CONSOLIDACION"));
    await Generated("central RESOLUCIONES.FECHA_RESOLUCION", () => Date(c, $"INSERT INTO DB_RESOLUCIONES_CONFLICTO (AUTOR_ID, TIPO_OBJETO, NOMBRE_OBJETO, HASH_OFICIAL_BASE) VALUES ('aux', 'TABLE', 'T_FECHAS', '{a}') RETURNING FECHA_RESOLUCION"));
    await Generated("central REGLAS_EXCLUSION.FECHA_ALTA", () => Date(c, "INSERT INTO DB_REGLAS_EXCLUSION (TIPO_OBJETO, NOMBRE_OBJETO) VALUES ('TABLE', 'T_EXCLUIDA') RETURNING FECHA_ALTA"));
    var obj = await Text(c, "INSERT INTO DB_OBJETOS_CLIENTE (TIPO_OBJETO, NOMBRE_OBJETO) VALUES ('TABLE', 'T_FECHAS') RETURNING COD_OBJETO");
    await Generated("central CAMBIOS_OBJETOS_CLIENTES.FECHA_REGISTRO", () => Date(c, $"INSERT INTO DB_CAMBIOS_OBJETOS_CLIENTES (COD_OBJETO, SQL_TEXT) VALUES ({obj}, 'prueba') RETURNING FECHA_REGISTRO"));
    await Generated("central ENTORNOS_MIGRACIONES.FECHA_APLICACION omitida", () => Date(c, $"INSERT INTO DB_ENTORNOS_MIGRACIONES (COD_ENTORNO, COD_SCRIPT, AUTOR_ID) VALUES ({env}, {script}, 'aux') RETURNING FECHA_APLICACION"));
    await Generated("central ENTORNOS_CAMBIOS_PEND.FECHA_DETECCION omitida", () => Date(c, $"INSERT INTO DB_ENTORNOS_CAMBIOS_PEND (COD_ENTORNO, EVENTO, TIPO_OBJETO, NOMBRE_OBJETO, AUTOR_ID) VALUES ({env}, 'CREATE', 'TABLE', 'T_OMITIDA', 'aux') RETURNING FECHA_DETECCION"));

    // D8: alta, modificación informada, corrección posterior, modificación omitida y baja.
    const string current = "SELECT FECHA_ACTUALIZACION FROM DB_HASHES_OBJETOS WHERE NOMBRE_OBJETO = 'T_FECHAS'";
    await Generated("central HASHES.FECHA_ACTUALIZACION en un alta que la omite", () => Date(c, $"INSERT INTO DB_HASHES_OBJETOS (TIPO_OBJETO, NOMBRE_OBJETO, HASH_OFICIAL, COD_SCRIPT) VALUES ('TABLE', 'T_FECHAS', '{a}', {script}) RETURNING FECHA_ACTUALIZACION"));
    script = await Script(c, "MODIFICACION", a, b, env); await Publish(c, script, env);
    await Generated("central HASHES: modificación con la fecha en la misma sentencia", () => Date(c, $"UPDATE DB_HASHES_OBJETOS SET HASH_OFICIAL = '{b}', COD_SCRIPT = {script}, FECHA_ACTUALIZACION = CURRENT_TIMESTAMP WHERE NOMBRE_OBJETO = 'T_FECHAS' RETURNING FECHA_ACTUALIZACION"));
    var before = await Date(c, current);
    await Task.Delay(50);
    var error = "aceptada";
    try { await Text(c, "UPDATE DB_HASHES_OBJETOS SET FECHA_ACTUALIZACION = CURRENT_TIMESTAMP WHERE NOMBRE_OBJETO = 'T_FECHAS'"); } catch (FbException ex) { error = ex.Message; }
    Check("central HASHES: rechaza cambiar después sólo la fecha", error.Contains("EX_MIG_HASH_SIN_RESPALDO") && await Date(c, current) == before);
    script = await Script(c, "MODIFICACION", b, d, env); await Publish(c, script, env);
    await Text(c, $"UPDATE DB_HASHES_OBJETOS SET HASH_OFICIAL = '{d}', COD_SCRIPT = {script} WHERE NOMBRE_OBJETO = 'T_FECHAS'");
    Check("central HASHES: una modificación que omite la fecha se acepta y conserva la anterior", await Date(c, current) == before && await Text(c, "SELECT HASH_OFICIAL FROM DB_HASHES_OBJETOS WHERE NOMBRE_OBJETO = 'T_FECHAS'") == d);
    // Otro objeto permanece vigente para que el respaldo también tenga una fecha de hash.
    var other = await Script(c, "ALTA", null, a, env, "T_VIGENTE"); await Publish(c, other, env);
    await Text(c, $"INSERT INTO DB_HASHES_OBJETOS (TIPO_OBJETO, NOMBRE_OBJETO, HASH_OFICIAL, COD_SCRIPT) VALUES ('TABLE', 'T_VIGENTE', '{a}', {other})");
    script = await Script(c, "BAJA", d, null, env);
    await Generated("central PUBLICACIONES: la baja consta en la publicación", () => Publish(c, script, env));
    await Text(c, "DELETE FROM DB_HASHES_OBJETOS WHERE NOMBRE_OBJETO = 'T_FECHAS'");
    Check("central HASHES: tras la baja no queda fila", await Text(c, "SELECT COUNT(*) FROM DB_HASHES_OBJETOS WHERE NOMBRE_OBJETO = 'T_FECHAS'") == "0");
    Check("central HASHES: sin triggers nuevos", string.Join(",", await Rows(c, HashTriggers)) == "BIUD_DB_HASHES_OBJETOS");

    await Exchange(c, "central ENTORNOS_CAMBIOS_PEND.FECHA_DETECCION", "DB_ENTORNOS_CAMBIOS_PEND", "FECHA_DETECCION", "COD_PENDIENTE",
        _ => Task.FromResult($"INSERT INTO DB_ENTORNOS_CAMBIOS_PEND (COD_ENTORNO, EVENTO, TIPO_OBJETO, NOMBRE_OBJETO, AUTOR_ID, FECHA_DETECCION) VALUES ({env}, 'ALTER', 'TABLE', 'T_FECHAS', 'aux', @f) RETURNING COD_PENDIENTE"));
    await Exchange(c, "central ENTORNOS_MIGRACIONES.FECHA_APLICACION", "DB_ENTORNOS_MIGRACIONES", "FECHA_APLICACION", "COD_ENTORNO_MIGRACION",
        async i => $"INSERT INTO DB_ENTORNOS_MIGRACIONES (COD_ENTORNO, COD_SCRIPT, AUTOR_ID, FECHA_APLICACION) VALUES ({env}, {await Script(c, "ALTA", null, a, env, "T_APLICADA_" + i)}, 'aux', @f) RETURNING COD_ENTORNO_MIGRACION");
}

async Task Client(FbConnection c)
{
    string a = new('a', 64), b = new('b', 64), d = new('d', 64);
    await Generated("cliente CONFIGURACIONES.FECHA_ACTUALIZACION por SPDB_CONFIGURAR_ENTORNO", async () =>
    {
        await Task.Delay(1500); // Separa la configuración del DEFAULT que tomó la instalación.
        await Text(c, "EXECUTE PROCEDURE SPDB_CONFIGURAR_ENTORNO('DEV')");
        return await Date(c, "SELECT FECHA_ACTUALIZACION FROM DB_CONFIGURACIONES");
    }, 1.5);
    await Generated("cliente VERSIONES_OBJETOS.FECHA_REGISTRO", () => Date(c, "INSERT INTO DB_VERSIONES_OBJETOS (NOMBRE_OBJETO, TIPO_OBJETO, VERSION_OBJETO) VALUES ('DB_AUX_FECHAS', 'TABLE', 1) RETURNING FECHA_REGISTRO"));
    await Generated("cliente OBJETOS_DESCARTADOS.FECHA_DESCARTE", () => Date(c, "INSERT INTO DB_OBJETOS_DESCARTADOS (TIPO_OBJETO, NOMBRE_OBJETO) VALUES ('TABLE', 'T_DESCARTADA') RETURNING FECHA_DESCARTE"));

    await Text(c, "UPDATE DB_CONFIGURACIONES SET ESTADO_BASELINE = 'INICIALIZADA', FECHA_ACTUALIZACION = CURRENT_TIMESTAMP");
    string op1 = Guid.NewGuid().ToString(), op2 = Guid.NewGuid().ToString();
    foreach (var (kind, column, sql) in new[]
    {
        ("ADQUISICION", "FECHA_ADQUISICION", $"EXECUTE PROCEDURE SPDB_ADQUIRIR_BLOQUEO_DEPLOY('{op1}', 'aux')"),
        ("RECUPERACION", "FECHA_ADQUISICION", $"EXECUTE PROCEDURE SPDB_RECUPERAR_BLOQUEO_DEPLOY('{op1}', '{op2}', 'aux', 'aux', 'prueba', 'prueba')"),
        ("LIBERACION", "FECHA_LIBERACION", $"EXECUTE PROCEDURE SPDB_LIBERAR_BLOQUEO_DEPLOY('{op2}')")
    })
    {
        await Generated($"cliente BLOQUEO_DEPLOY.{column} por {kind}", async () => { await Text(c, sql); return await Date(c, $"SELECT {column} FROM DB_BLOQUEO_DEPLOY"); });
        await Generated($"cliente HISTORIAL_BLOQUEOS.FECHA_EVENTO de {kind}", () => Date(c, $"SELECT FECHA_EVENTO FROM DB_HISTORIAL_BLOQUEOS WHERE TIPO_EVENTO = '{kind}'"));
        if (kind != "LIBERACION") Check($"cliente SPDB_ESTADO_BLOQUEO_DEPLOY devuelve FECHA_ADQUISICION tras {kind}",
            await Date(c, "SELECT FECHA_ADQUISICION FROM SPDB_ESTADO_BLOQUEO_DEPLOY") == await Date(c, "SELECT FECHA_ADQUISICION FROM DB_BLOQUEO_DEPLOY"));
    }

    await Generated("cliente MIGRACIONES.FECHA_APLICACION omitida", () => Date(c, $"INSERT INTO DB_MIGRACIONES (ID_OPERACION, COD_SCRIPT_OFICIAL, NOMBRE_SCRIPT_OFICIAL, ORIGEN) VALUES ('{op1}', 1, 'fechas.sql', 'AUX') RETURNING FECHA_APLICACION"));
    await Generated("cliente MIGRACIONES.FECHA_CONSOLIDACION informada por quien consolida", () => Date(c, "UPDATE DB_MIGRACIONES SET CONSOLIDADA = 1, FECHA_CONSOLIDACION = CURRENT_TIMESTAMP WHERE COD_SCRIPT_OFICIAL = 1 RETURNING FECHA_CONSOLIDACION"));

    // D8: alta, modificación informada, omitida, DDL directo y baja lógica.
    const string current = "SELECT FECHA_ACTUALIZACION FROM DB_HASHES_OBJETOS WHERE NOMBRE_OBJETO = 'T_FECHAS'";
    await Generated("cliente HASHES.FECHA_ACTUALIZACION en un alta que la omite", () => Date(c, $"INSERT INTO DB_HASHES_OBJETOS (TIPO_OBJETO, NOMBRE_OBJETO, HASH_ACTUAL, VERSION_CANONICALIZACION) VALUES ('TABLE', 'T_FECHAS', '{a}', 1) RETURNING FECHA_ACTUALIZACION"));
    await Generated("cliente HASHES: modificación con la fecha en la misma sentencia", () => Date(c, $"UPDATE DB_HASHES_OBJETOS SET HASH_ACTUAL = '{b}', FECHA_ACTUALIZACION = CURRENT_TIMESTAMP WHERE NOMBRE_OBJETO = 'T_FECHAS' RETURNING FECHA_ACTUALIZACION"));
    var before = await Date(c, current);
    await Task.Delay(50);
    await Text(c, $"UPDATE DB_HASHES_OBJETOS SET HASH_ACTUAL = '{d}' WHERE NOMBRE_OBJETO = 'T_FECHAS'");
    Check("cliente HASHES: una modificación que omite la fecha se acepta y conserva la anterior", await Date(c, current) == before);
    foreach (var ddl in new[] { "CREATE TABLE T_FECHAS (ID INTEGER)", "ALTER TABLE T_FECHAS ADD OTRO INTEGER" })
        await Generated($"cliente AUDITORIA_CAMBIOS.FECHA_AUDITORIA de {ddl[..6].Trim()} directo", async () => { await Text(c, ddl); return await Date(c, "SELECT FIRST 1 FECHA_AUDITORIA FROM DB_AUDITORIA_CAMBIOS WHERE NOMBRE_OBJETO = 'T_FECHAS' ORDER BY COD_AUDITORIA DESC"); });
    Check("cliente AUDITORIA_CAMBIOS: un evento por DDL", await Text(c, "SELECT COUNT(*) FROM DB_AUDITORIA_CAMBIOS WHERE NOMBRE_OBJETO = 'T_FECHAS'") == "2");
    Check("cliente HASHES: un DDL directo no cambia el hash ni su fecha", await Date(c, current) == before && await Text(c, "SELECT HASH_ACTUAL FROM DB_HASHES_OBJETOS WHERE NOMBRE_OBJETO = 'T_FECHAS'") == d);
    await Generated("cliente HASHES: baja lógica con la fecha en la misma sentencia", () => Date(c, "UPDATE DB_HASHES_OBJETOS SET EXISTE_ACTUAL = 0, HASH_ACTUAL = NULL, FECHA_ACTUALIZACION = CURRENT_TIMESTAMP WHERE NOMBRE_OBJETO = 'T_FECHAS' RETURNING FECHA_ACTUALIZACION"));
    Check("cliente HASHES: sin triggers nuevos", (await Rows(c, HashTriggers)).Count == 0);

    await Exchange(c, "cliente MIGRACIONES.FECHA_APLICACION", "DB_MIGRACIONES", "FECHA_APLICACION", "COD_MIGRACION",
        i => Task.FromResult($"INSERT INTO DB_MIGRACIONES (ID_OPERACION, COD_SCRIPT_OFICIAL, NOMBRE_SCRIPT_OFICIAL, ORIGEN, FECHA_APLICACION) VALUES ('{Guid.NewGuid()}', {100 + i}, 'fechas-{i}.sql', 'AUX', @f) RETURNING COD_MIGRACION"));
}

// Ida y vuelta con horas únicas; hora ambigua, inexistente y rechazo de fechas sin instante inequívoco.
async Task Exchange(FbConnection c, string label, string table, string column, string key, Func<int, Task<string>> insert)
{
    var n = 0;
    async Task<string> Write(DateTime local) => await Text(c, await insert(n++), ("@f", local));
    async Task<DateTime> Raw(string id) => await Date(c, $"SELECT {column} FROM {table} WHERE {key} = {id}");
    var unique = new List<(string Id, DateTime Utc)>();
    foreach (var instant in new[]
    {
        DateTimeOffset.UtcNow, new DateTimeOffset(2026, 12, 27, 18, 40, 0, TimeSpan.Zero),
        new DateTimeOffset(2027, 1, 1, 1, 30, 0, TimeSpan.Zero),      // 22:30 del día y año anteriores
        new DateTimeOffset(2009, 1, 15, 12, 0, 0, TimeSpan.Zero),     // horario de verano, UTC-2
        new DateTimeOffset(2026, 7, 1, 9, 15, 30, TimeSpan.FromHours(5)).AddTicks(1_234_567)
    })
    {
        var id = await Write(Argentina.ToLocal(instant));
        unique.Add((id, instant.UtcDateTime));
        var read = Argentina.Read(await Raw(id));
        Check($"{label}: ida y vuelta de {instant:yyyy-MM-dd HH:mm:ss.fffffff zzz}", read.State == LocalTime.Unique && read.Instants.Single() == Truncate(instant.UtcDateTime));
    }

    var ambiguous = new DateTime(2009, 3, 14, 23, 30, 0);
    var candidates = new[] { new DateTime(2009, 3, 15, 1, 30, 0, DateTimeKind.Utc), new DateTime(2009, 3, 15, 2, 30, 0, DateTimeKind.Utc) };
    var special = new List<(string Id, DateTime Local)>();
    foreach (var instant in candidates)
    {
        var id = await Write(Argentina.ToLocal(instant)); special.Add((id, ambiguous));
        var read = Argentina.Read(await Raw(id));
        Check($"{label}: {instant:HH:mm} UTC en la hora repetida se guarda y se lee como ambigua con sus dos instantes", read.Local == ambiguous && read.State == LocalTime.Ambiguous && read.Instants.SequenceEqual(candidates));
    }
    var missing = new DateTime(2008, 10, 19, 0, 30, 0);
    var missingId = await Write(missing); special.Add((missingId, missing));
    var gap = Argentina.Read(await Raw(missingId));
    Check($"{label}: la hora inexistente se informa sin instante UTC", gap.Local == missing && gap.State == LocalTime.Missing && gap.Instants.Length == 0);

    var count = await Text(c, $"SELECT COUNT(*) FROM {table}");
    var rejected = 0;
    foreach (var kind in new[] { DateTimeKind.Local, DateTimeKind.Unspecified })
        try { await Write(Argentina.ToLocal(DateTime.SpecifyKind(DateTime.UtcNow, kind))); } catch (ArgumentException) { rejected++; }
    Check($"{label}: Local y Unspecified no llegan a la base", rejected == 2 && await Text(c, $"SELECT COUNT(*) FROM {table}") == count);

    // Una sola lectura de la tabla: los registros especiales no impiden leer los demás ni cambian.
    var all = new Dictionary<string, Reading>();
    await using (var cmd = new FbCommand($"SELECT {key}, {column} FROM {table}", c))
    await using (var reader = await cmd.ExecuteReaderAsync())
        while (await reader.ReadAsync()) all[reader.GetInt32(0).ToString()] = Argentina.Read(reader.GetDateTime(1));
    Check($"{label}: se leen las {all.Count} filas y las especiales no cambiaron", all.Count.ToString() == count
        && unique.All(u => all[u.Id].Instants.Single() == Truncate(u.Utc)) && special.All(s => all[s.Id].Local == s.Local && all[s.Id].Instants.Length != 1));
}

async Task Compare()
{
    var columns = await Rows(first, DateColumns);
    Check($"ambas bases tienen las mismas {columns.Count} columnas de fecha", columns.Count is 10 or 11 && columns.SequenceEqual(await Rows(second, DateColumns)));
    foreach (var column in columns)
    {
        var p = column.Split('.');
        // La clave primaria está en las primeras columnas de cada tabla.
        var keys = (await Rows(first, $"SELECT FIRST 2 TRIM(RDB$FIELD_NAME) FROM RDB$RELATION_FIELDS WHERE RDB$RELATION_NAME = '{p[0]}' ORDER BY RDB$FIELD_POSITION")).ToArray();
        var sql = $"SELECT {keys[0]} || '|' || COALESCE({keys[1]}, '-') || '|' || COALESCE({p[1]}, 'NULL') FROM {p[0]} ORDER BY {keys[0]}, {keys[1]}";
        var original = await Rows(first, sql);
        var filled = original.Count(r => !r.EndsWith("|NULL"));
        Check($"{column}: {filled} fechas idénticas en {original.Count} filas", filled > 0 && original.SequenceEqual(await Rows(second, sql)));
    }
}

async Task Section(string engine, Func<Task> run)
{
    try { await run(); }
    catch (Exception ex) { Check($"{engine}: error de prueba {ex.GetType().Name}: {ex.Message.ReplaceLineEndings(" / ")}", false); }
}
async Task Generated(string label, Func<Task<DateTime>> operation, double skip = 0)
{
    var before = Argentina.Now.AddSeconds(skip);
    var value = await operation();
    var after = Argentina.Now;
    Check($"{label} = {value:HH:mm:ss.fff}", value >= before.AddSeconds(-1) && value <= after.AddSeconds(1));
}
static async Task<string> Script(FbConnection c, string change, string? before, string? after, string env, string obj = "T_FECHAS")
{
    static string Sql(string? hash) => hash is null ? "NULL" : $"'{hash}'";
    var id = await Text(c, $"INSERT INTO DB_SCRIPTS_MIGRACIONES (NOMBRE, COD_ENTORNO_ORIGEN, AUTOR_ID) VALUES ('{Guid.NewGuid()}', {env}, 'aux') RETURNING COD_SCRIPT");
    await Text(c, $"INSERT INTO DB_SCRIPTS_MIGRACIONES_OBJETOS (COD_SCRIPT, ORDEN_EJECUCION, TIPO_OBJETO, NOMBRE_OBJETO, TIPO_CAMBIO, HASH_OFICIAL_ANTERIOR, HASH_RESULTANTE, SQL_TEXT) VALUES ({id}, 1, 'TABLE', '{obj}', '{change}', {Sql(before)}, {Sql(after)}, 'prueba')");
    return id;
}
static Task<DateTime> Publish(FbConnection c, string script, string env) => Date(c, $"INSERT INTO DB_PUBLICACIONES_MIGRACIONES (ID_OPERACION, COD_SCRIPT, COD_ENTORNO_ORIGEN, AUTOR_ID) VALUES ('{Guid.NewGuid()}', {script}, {env}, 'aux') RETURNING FECHA_CONFIRMACION");

// Firebird guarda décimas de milisegundo.
static DateTime Truncate(DateTime value) => new(value.Ticks - value.Ticks % 1000, value.Kind);
void Check(string label, bool ok) { if (!ok) failed++; Console.WriteLine($"  {(ok ? "CUMPLE   " : "NO CUMPLE")} {label}"); }
static async Task<FbConnection> Open(string name)
{
    var path = Path.Combine(Directory.GetCurrentDirectory(), "database", name + ".FDB");
    if (!File.Exists(path)) throw new InvalidOperationException($"No existe {name}; ejecutar desde la raíz del repositorio.");
    var c = new FbConnection(new FbConnectionStringBuilder
    {
        DataSource = "localhost", Database = path, Charset = "UTF8", Dialect = 3, Pooling = false,
        UserID = Environment.GetEnvironmentVariable("FIREBIRD_USER"), Password = Environment.GetEnvironmentVariable("FIREBIRD_PASSWORD")
    }.ToString());
    await c.OpenAsync();
    return c;
}
static async Task<object?> Scalar(FbConnection c, string sql, (string, object?)[] p)
{
    await using var cmd = new FbCommand(sql, c);
    foreach (var (n, v) in p) cmd.Parameters.AddWithValue(n, v);
    return await cmd.ExecuteScalarAsync();
}
static async Task<string> Text(FbConnection c, string sql, params (string, object?)[] p) => Convert.ToString(await Scalar(c, sql, p)) ?? "";
static async Task<DateTime> Date(FbConnection c, string sql) => (DateTime)(await Scalar(c, sql, Array.Empty<(string, object?)>()))!;
static async Task<List<string>> Rows(FbConnection c, string sql)
{
    await using var cmd = new FbCommand(sql, c);
    await using var reader = await cmd.ExecuteReaderAsync();
    var rows = new List<string>();
    while (await reader.ReadAsync()) rows.Add(Convert.ToString(reader.GetValue(0)) ?? "");
    return rows;
}

partial class Program
{
    const string HashTriggers = "SELECT TRIM(RDB$TRIGGER_NAME) FROM RDB$TRIGGERS WHERE RDB$RELATION_NAME = 'DB_HASHES_OBJETOS' AND COALESCE(RDB$SYSTEM_FLAG, 0) = 0";
    const string DateColumns = @"SELECT TRIM(R.RDB$RELATION_NAME) || '.' || TRIM(R.RDB$FIELD_NAME) FROM RDB$RELATION_FIELDS R
        WHERE R.RDB$FIELD_SOURCE IN ('DM_FECHA', 'DM_MIG_FECHA') ORDER BY R.RDB$RELATION_NAME, R.RDB$FIELD_NAME";
}

enum LocalTime { Unique, Ambiguous, Missing }
sealed record Reading(DateTime Local, LocalTime State, DateTime[] Instants);

// Regla de intercambio de database/migraciones/README.md.
static class Argentina
{
    static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");
    public static DateTime Now => ToLocal(DateTime.UtcNow);
    public static DateTime ToLocal(DateTimeOffset instant) => ToLocal(instant.UtcDateTime);
    public static DateTime ToLocal(DateTime utc) => utc.Kind == DateTimeKind.Utc
        ? TimeZoneInfo.ConvertTimeFromUtc(utc, Zone)
        : throw new ArgumentException("La fecha debe ser UTC o incluir su desplazamiento.", nameof(utc));
    public static Reading Read(DateTime local)
    {
        // ConvertTimeToUtc elegiría en silencio un instante para una hora ambigua.
        if (Zone.IsInvalidTime(local)) return new(local, LocalTime.Missing, Array.Empty<DateTime>());
        if (Zone.IsAmbiguousTime(local)) return new(local, LocalTime.Ambiguous, Zone.GetAmbiguousTimeOffsets(local).Select(o => DateTime.SpecifyKind(local - o, DateTimeKind.Utc)).Order().ToArray());
        return new(local, LocalTime.Unique, new[] { TimeZoneInfo.ConvertTimeToUtc(local, Zone) });
    }
}
