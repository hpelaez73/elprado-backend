// Ronda 4 (M55A-27 a M55A-30): contrato central-cliente. Ejecutar desde la raíz del repositorio.
// Simula capacidad de representación; no certifica publicación ni ejecución. Todo termina en ROLLBACK,
// porque una publicación confirmada no puede borrarse. La única excepción es la publicación de
// Confirmed(), que M55A-28 necesita ver desde otra transacción: se crea una vez y se reutiliza.
using System.Security.Cryptography;
using System.Text;
using FirebirdSql.Data.FirebirdClient;

Console.OutputEncoding = new UTF8Encoding(false);
var unmet = 0;
var cases = new (string Id, Func<Session, Session, Task> Run)[] { ("M55A-27", M27), ("M55A-28", M28), ("M55A-29", M29), ("M55A-30", M30) };
var failed = 0;
foreach (var (id, run) in cases)
{
    if (args.Length > 0 && !args.Contains(id)) continue;
    unmet = 0;
    Console.WriteLine(id);
    if (id == "M55A-28") await Confirmed();
    var before = await Residue();
    await using (var central = await Session.Open("MIG_REPOSITORIO"))
    await using (var local = await Session.Open("MIG_DEV"))
    {
        try { await run(central, local); }
        catch (Exception ex) { unmet++; Console.WriteLine($"  ERROR DE PRUEBA {ex.GetType().Name}: {ex.Message.ReplaceLineEndings(" / ")}"); }
        await central.Tx.RollbackAsync(); await local.Tx.RollbackAsync();
    }
    Check("rollback sin residuos desde conexión nueva", before == await Residue());
    if (unmet > 0) failed++;
    Console.WriteLine($"{id} {(unmet == 0 ? "PASS" : $"FAIL ({unmet} comprobaciones no cumplidas)")}");
}
return failed == 0 ? 0 : 1;

async Task M27(Session r, Session c)
{
    var op = Guid.NewGuid().ToString();
    var (script, pub) = await Publish(r, op, "M55A-27.sql");
    await Consolidate(c, op, script, "M55A-27.sql");
    Check("operación y script (ID y nombre) idénticos en ambas bases",
        await r.Text($"SELECT P.ID_OPERACION || '|' || S.COD_SCRIPT || '|' || S.NOMBRE FROM DB_PUBLICACIONES_MIGRACIONES P JOIN DB_SCRIPTS_MIGRACIONES S ON S.COD_SCRIPT = P.COD_SCRIPT WHERE P.COD_PUBLICACION = {pub}")
        == await c.Text($"SELECT ID_OPERACION || '|' || COD_SCRIPT_OFICIAL || '|' || NOMBRE_SCRIPT_OFICIAL FROM DB_MIGRACIONES WHERE ID_OPERACION = '{op}'"));
    await Rejected("reintento local de la misma operación", () => Consolidate(c, op, script + 1, "M55A-27-otro.sql"));
    await Rejected("mismo script local con otra operación", () => Consolidate(c, Guid.NewGuid().ToString(), script, "M55A-27-otro.sql"));

    var letters = "abcdefab-cdef-abcd-efab-" + Guid.NewGuid().ToString("N")[..12];
    await Publish(r, letters, "M55A-27-min.sql");
    await Rejected("central: mismo UUID en mayúsculas como otra operación", () => Publish(r, letters.ToUpperInvariant(), "M55A-27-may.sql"));
    await Consolidate(c, letters, script + 10, "M55A-27-min.sql");
    await Rejected("cliente: mismo UUID en mayúsculas como otra operación", () => Consolidate(c, letters.ToUpperInvariant(), script + 11, "M55A-27-may.sql"));
    const string notHex = "zzzzzzzz-zzzz-zzzz-zzzz-zzzzzzzzzzzz";
    await Rejected("central: UUID no hexadecimal", () => Publish(r, notHex, "M55A-27-z.sql"));
    await Rejected("cliente: UUID no hexadecimal", () => Consolidate(c, notHex, script + 12, "M55A-27-z.sql"));

    foreach (var (alias, expected) in new[] { ("MIG_DEV", "DEV"), ("MIG_PROD_A", "PROD_A"), ("MIG_PROD_B", "PROD_B") })
    {
        await using var x = await Session.Open(alias);
        var actual = await x.Text("SELECT TRIM(ENTORNO) FROM DB_CONFIGURACIONES WHERE COD_CONFIGURACION = 1");
        Check($"{alias}: ENTORNO local = {expected} y existe en el central (observado {actual})",
            actual == expected && await r.Count($"SELECT COUNT(*) FROM DB_ENTORNOS WHERE NOMBRE = '{actual}'") == 1);
    }

    await Audit(r, pub, op, "1");
    await Rejected("auditoría repetida '1'", () => Audit(r, pub, op, "1"));
    foreach (var alias in new[] { "01", " 1", "+1", "abc", "", "0", "-1" })
        await Rejected($"H04: identificador de auditoría no canónico '{alias}'", () => Audit(r, pub, op, alias));
    var other = Guid.NewGuid().ToString();
    var (_, pub2) = await Publish(r, other, "M55A-27-b.sql");
    Console.WriteLine("  observación: misma auditoría de DEV en otra operación central = " + await Observe(() => Audit(r, pub2, other, "1")));
}

async Task M28(Session r, Session c)
{
    foreach (var sql in new[] { "CREATE TABLE M55A28_T (ID INTEGER)", "ALTER TABLE M55A28_T ADD A INTEGER", "ALTER TABLE M55A28_T ADD B INTEGER" }) await c.Exec(sql);
    var audits = (await c.Text("SELECT LIST(COD_AUDITORIA) FROM (SELECT COD_AUDITORIA FROM DB_AUDITORIA_CAMBIOS WHERE NOMBRE_OBJETO = 'M55A28_T' ORDER BY COD_AUDITORIA)")).Split(',');
    Check("tres DDL reales generan tres auditorías", audits.Length == 3);
    var op = Guid.NewGuid().ToString();
    var (script, pub) = await Publish(r, op, "M55A-28.sql");
    var migration = await Consolidate(c, op, script, "M55A-28.sql");
    foreach (var a in audits[..2])
    {
        await Audit(r, pub, op, a);
        await c.Exec($"INSERT INTO DB_MIGRACIONES_AUDITORIAS (COD_MIGRACION, COD_AUDITORIA) VALUES ({migration}, {a})");
    }
    Check("central y cliente contienen exactamente las auditorías seleccionadas",
        await r.Text($"SELECT LIST(ID_AUDITORIA_ORIGEN) FROM (SELECT ID_AUDITORIA_ORIGEN FROM DB_PUBLICACIONES_AUDITORIAS WHERE ID_OPERACION = '{op}' ORDER BY CAST(ID_AUDITORIA_ORIGEN AS INTEGER))") == string.Join(",", audits[..2])
        && await c.Text($"SELECT LIST(COD_AUDITORIA) FROM (SELECT COD_AUDITORIA FROM DB_MIGRACIONES_AUDITORIAS WHERE COD_MIGRACION = {migration} ORDER BY COD_AUDITORIA)") == string.Join(",", audits[..2]));
    Check("la auditoría posterior permanece pendiente",
        await c.Text("SELECT LIST(A.COD_AUDITORIA) FROM DB_AUDITORIA_CAMBIOS A LEFT JOIN DB_MIGRACIONES_AUDITORIAS M ON M.COD_AUDITORIA = A.COD_AUDITORIA WHERE A.NOMBRE_OBJETO = 'M55A28_T' AND M.COD_AUDITORIA IS NULL") == audits[2]);
    var second = await Consolidate(c, Guid.NewGuid().ToString(), script + 1, "M55A-28-b.sql");
    await Rejected("cliente: auditoría ya incluida en otra migración", () => c.Exec($"INSERT INTO DB_MIGRACIONES_AUDITORIAS (COD_MIGRACION, COD_AUDITORIA) VALUES ({second}, {audits[0]})"));
    await Rejected("cliente: auditoría inexistente", () => c.Exec($"INSERT INTO DB_MIGRACIONES_AUDITORIAS (COD_MIGRACION, COD_AUDITORIA) VALUES ({second}, 2147483647)"));

    await r.Exec($"UPDATE DB_PUBLICACIONES_MIGRACIONES SET ESTADO_CONSOLIDACION = 'CONSOLIDADA', FECHA_CONSOLIDACION_UTC = CURRENT_TIMESTAMP WHERE COD_PUBLICACION = {pub}");
    await Rejected("H01: auditoría nueva en publicación ya consolidada", () => Audit(r, pub, op, audits[2]));
    await Rejected("H01: modificar auditoría publicada", () => r.Exec($"UPDATE DB_PUBLICACIONES_AUDITORIAS SET ID_AUDITORIA_ORIGEN = 2147483647 WHERE COD_PUBLICACION = {pub}"));
    var (oldOp, oldPub) = await Confirmed();
    var auditsBefore = await r.Text($"SELECT LIST(ID_AUDITORIA_ORIGEN) FROM DB_PUBLICACIONES_AUDITORIAS WHERE COD_PUBLICACION = {oldPub}");
    await Rejected("H01: auditoría desde otra transacción en publicación PENDIENTE", () => Audit(r, oldPub, oldOp, "2"), "EX_MIG_AUDITORIA_INMUTABLE");
    await r.Exec($"UPDATE DB_PUBLICACIONES_MIGRACIONES SET ESTADO_CONSOLIDACION = 'CONSOLIDADA', FECHA_CONSOLIDACION_UTC = CURRENT_TIMESTAMP WHERE COD_PUBLICACION = {oldPub}");
    await Rejected("H01: auditoría desde otra transacción en publicación CONSOLIDADA", () => Audit(r, oldPub, oldOp, "2"), "EX_MIG_AUDITORIA_INMUTABLE");
    Check("la publicación confirmada conserva su conjunto de auditorías", auditsBefore == "1"
        && await r.Text($"SELECT LIST(ID_AUDITORIA_ORIGEN) FROM DB_PUBLICACIONES_AUDITORIAS WHERE COD_PUBLICACION = {oldPub}") == auditsBefore);
    var draft = await Script(r, "M55A-28-sin-publicar.sql");
    await Detail(r, draft, "M55A28_X", "ALTA", null, Hash("x"), 9);
    await Rejected("H01: mover un detalle ajeno hacia un script publicado", () => r.Exec($"UPDATE DB_SCRIPTS_MIGRACIONES_OBJETOS SET COD_SCRIPT = {script} WHERE COD_SCRIPT = {draft}"));
    await Rejected("H01: sacar un detalle de un script publicado", () => r.Exec($"UPDATE DB_SCRIPTS_MIGRACIONES_OBJETOS SET COD_SCRIPT = {draft} WHERE COD_SCRIPT = {script}"));
    Console.WriteLine($"  detalles restantes en el script publicado: {await r.Count($"SELECT COUNT(*) FROM DB_SCRIPTS_MIGRACIONES_OBJETOS WHERE COD_SCRIPT = {script}")} de 1");
}

async Task M29(Session r, Session c)
{
    var pairs = new[]
    {
        ("DB_PUBLICACIONES_MIGRACIONES.ID_OPERACION", "DB_MIGRACIONES.ID_OPERACION"),
        ("DB_SCRIPTS_MIGRACIONES.COD_SCRIPT", "DB_MIGRACIONES.COD_SCRIPT_OFICIAL"),
        ("DB_SCRIPTS_MIGRACIONES.NOMBRE", "DB_MIGRACIONES.NOMBRE_SCRIPT_OFICIAL"),
        ("DB_SCRIPTS_MIGRACIONES.NOMBRE_CHANGE", "DB_AUDITORIA_CAMBIOS.NOMBRE_CHANGE"),
        ("DB_SCRIPTS_MIGRACIONES_OBJETOS.TIPO_OBJETO", "DB_MIGRACIONES_OBJETOS.TIPO_OBJETO"),
        ("DB_SCRIPTS_MIGRACIONES_OBJETOS.NOMBRE_OBJETO", "DB_MIGRACIONES_OBJETOS.NOMBRE_OBJETO"),
        ("DB_SCRIPTS_MIGRACIONES_OBJETOS.TIPO_CAMBIO", "DB_MIGRACIONES_OBJETOS.TIPO_CAMBIO"),
        ("DB_SCRIPTS_MIGRACIONES_OBJETOS.HASH_RESULTANTE", "DB_MIGRACIONES_OBJETOS.HASH_RESULTANTE"),
        ("DB_SCRIPTS_MIGRACIONES_OBJETOS.SQL_TEXT", "DB_AUDITORIA_CAMBIOS.SQL_TEXT"),
        ("DB_HASHES_OBJETOS.HASH_OFICIAL", "DB_HASHES_OBJETOS.HASH_OFICIAL"),
        ("DB_PUBLICACIONES_AUDITORIAS.ID_AUDITORIA_ORIGEN", "DB_AUDITORIA_CAMBIOS.COD_AUDITORIA"),
    };
    foreach (var (a, b) in pairs) Console.WriteLine($"  tipo {a} = {await Type(r, a)} ; {b} = {await Type(c, b)}");
    foreach (var i in new[] { 0, 1, 6, 7, 9, 10 }) Check($"tipo físico idéntico: {pairs[i].Item1}", await Type(r, pairs[i].Item1) == await Type(c, pairs[i].Item2));

    var hash = Hash("CREATE TABLE Ñ");
    var name31 = "M55A29_" + new string('N', 24);
    await c.Exec($"CREATE TABLE {name31} (ID INTEGER)");
    Check("nombre de 31 caracteres auditado sin truncar", await c.Text($"SELECT NOMBRE_OBJETO FROM DB_AUDITORIA_CAMBIOS WHERE NOMBRE_OBJETO STARTING WITH 'M55A29_'") == name31);
    await Rejected("Firebird 3: identificador de 32 caracteres", () => c.Exec($"CREATE TABLE {name31}N (ID INTEGER)"));
    var script = await Script(r, "M55A-29.sql");
    await Detail(r, script, name31, "ALTA", null, hash, 1);
    Check("H05: nombre de 31 caracteres y hash sin truncar en el central", await r.Text($"SELECT NOMBRE_OBJETO || HASH_RESULTANTE FROM DB_SCRIPTS_MIGRACIONES_OBJETOS WHERE COD_SCRIPT = {script}") == name31 + hash);
    await Rejected("H05: central rechaza (no trunca) nombre de 51 caracteres", () => Detail(r, script, new string('N', 51), "ALTA", null, hash, 2));

    var migration = await Consolidate(c, Guid.NewGuid().ToString(), script, "M55A-29.sql");
    foreach (var (label, bad) in new[] { ("63 caracteres", hash[..63]), ("65 caracteres", hash + "0"), ("mayúsculas", hash.ToUpperInvariant()), ("no hexadecimal", new string('g', 64)) })
    {
        await Rejected($"central: hash {label}", () => Detail(r, script, "M55A29_H", "ALTA", null, bad, 3));
        await Rejected($"cliente: hash {label}", () => LocalDetail(c, migration, "M55A29_H", "ALTA", null, bad, 3));
    }
    // Un nombre aceptado por el central debe poder consolidarse en el cliente sin alterarse.
    var n = 0;
    foreach (var name in new[] { "M55A-29-ñandú.sql", "M55A-29-€.sql", "M55A-29-" + new string('ñ', 243) + ".sql" })
    {
        var label = name.Length > 40 ? $"nombre de {name.Length} caracteres" : name;
        var atCentral = await Observe(() => Script(r, name));
        var atClient = await Observe(() => Consolidate(c, Guid.NewGuid().ToString(), script + 100 + n++, name));
        Check($"script '{label}': central {Short(atCentral)}, cliente {Short(atClient)}", Short(atCentral) == Short(atClient));
        if (Short(atCentral) == "PERMITIDO" && Short(atClient) == "PERMITIDO")
            Check($"script '{label}': idéntico al releer", await r.Count("SELECT COUNT(*) FROM DB_SCRIPTS_MIGRACIONES WHERE NOMBRE = @n", ("@n", name)) == 1
                && await c.Text("SELECT NOMBRE_SCRIPT_OFICIAL FROM DB_MIGRACIONES WHERE NOMBRE_SCRIPT_OFICIAL = @n", ("@n", name)) == name);
    }
}

async Task M30(Session r, Session c)
{
    const string obj = "M55A30_OBJETO";
    string h1 = Hash("v1"), h2 = Hash("v2");
    async Task<int> Step(string change, string? before, string? after, string file)
    {
        var script = await Script(r, file);
        await Detail(r, script, obj, change, before, after, 1);
        var op = Guid.NewGuid().ToString();
        await r.Exec($"INSERT INTO DB_PUBLICACIONES_MIGRACIONES (ID_OPERACION, COD_SCRIPT, COD_ENTORNO_ORIGEN, AUTOR_ID) VALUES ('{op}', {script}, (SELECT COD_ENTORNO FROM DB_ENTORNOS WHERE NOMBRE = 'DEV'), 'M55A')");
        await LocalDetail(c, await Consolidate(c, op, script, file), obj, change, before, after, 1);
        return script;
    }
    const string unsupported = "EX_MIG_HASH_SIN_RESPALDO";
    Task Official(string hash, int script) => r.Exec($"UPDATE DB_HASHES_OBJETOS SET HASH_OFICIAL = '{hash}', COD_SCRIPT = {script} WHERE NOMBRE_OBJETO = '{obj}'");
    // El hash vigente sólo sigue a una publicación: el de un script sin publicar se rechaza.
    var draft = await Script(r, "M55A-30-control.sql");
    await Detail(r, draft, obj, "ALTA", null, h1, 1);
    await Rejected("H06 central: hash de un script no publicado", () => r.Exec($"INSERT INTO DB_HASHES_OBJETOS (TIPO_OBJETO, NOMBRE_OBJETO, HASH_OFICIAL, COD_SCRIPT) VALUES ('TABLE', '{obj}', '{h1}', {draft})"), unsupported);
    await r.Exec($"DELETE FROM DB_SCRIPTS_MIGRACIONES_OBJETOS WHERE COD_SCRIPT = {draft}");

    var s1 = await Step("ALTA", null, h1, "M55A-30-1.sql");
    await r.Exec($"INSERT INTO DB_HASHES_OBJETOS (TIPO_OBJETO, NOMBRE_OBJETO, HASH_OFICIAL, COD_SCRIPT) VALUES ('TABLE', '{obj}', '{h1}', {s1})");
    await c.Exec($"INSERT INTO DB_HASHES_OBJETOS (TIPO_OBJETO, NOMBRE_OBJETO, HASH_LOCAL, HASH_ACTUAL, HASH_OFICIAL, VERSION_CANONICALIZACION) VALUES ('TABLE', '{obj}', '{h1}', '{h1}', '{h1}', 1)");
    await Rejected("H06 central: cambio sin publicación que lo respalde", () => Official(h2, s1), unsupported);
    var s2 = await Step("MODIFICACION", h1, h2, "M55A-30-2.sql");
    await Rejected("H06 central: hash distinto del declarado", () => Official(Hash("v3"), s2), unsupported);
    await Allowed("H06 central: MODIFICACION actualiza el hash oficial vigente", () => Official(h2, s2));
    await Allowed("cliente: MODIFICACION actualiza referencias", () => c.Exec($"UPDATE DB_HASHES_OBJETOS SET HASH_LOCAL = '{h2}', HASH_ACTUAL = '{h2}', HASH_OFICIAL = '{h2}' WHERE NOMBRE_OBJETO = '{obj}'"));
    var s3 = await Step("MODIFICACION", h2, h1, "M55A-30-3.sql");
    await Allowed("H06 central: el hash vuelve a v1 con una publicación nueva", () => Official(h1, s3));
    await Rejected("H06 central: reutilizar la publicación v1 -> v2, que ya no es la última", () => Official(h2, s2), unsupported);
    await Rejected("H06 central: eliminar el hash sin una BAJA publicada", () => r.Exec($"DELETE FROM DB_HASHES_OBJETOS WHERE NOMBRE_OBJETO = '{obj}'"), unsupported);
    await Step("BAJA", h1, null, "M55A-30-4.sql");
    await Allowed("H06 central: BAJA elimina el hash oficial vigente", () => r.Exec($"DELETE FROM DB_HASHES_OBJETOS WHERE NOMBRE_OBJETO = '{obj}'"));
    await Allowed("cliente: BAJA deja ausencia sin hash", () => c.Exec($"UPDATE DB_HASHES_OBJETOS SET HASH_LOCAL = NULL, HASH_ACTUAL = NULL, HASH_OFICIAL = NULL, EXISTE_ACTUAL = 0 WHERE NOMBRE_OBJETO = '{obj}'"));
    Console.WriteLine($"  hash oficial central al final: {await r.Text($"SELECT COALESCE((SELECT CASE HASH_OFICIAL WHEN '{h1}' THEN 'v1 (obsoleto)' ELSE 'v2' END FROM DB_HASHES_OBJETOS WHERE NOMBRE_OBJETO = '{obj}'), 'ausente') FROM RDB$DATABASE")}");
    var history = $"ALTA:-:{h1},MODIFICACION:{h1}:{h2},MODIFICACION:{h2}:{h1},BAJA:{h1}:-";
    Check("central: historial de cuatro cambios intacto", await r.Text($"SELECT LIST(X) FROM (SELECT TRIM(TIPO_CAMBIO) || ':' || TRIM(COALESCE(HASH_OFICIAL_ANTERIOR, '-')) || ':' || TRIM(COALESCE(HASH_RESULTANTE, '-')) X FROM DB_SCRIPTS_MIGRACIONES_OBJETOS WHERE NOMBRE_OBJETO = '{obj}' ORDER BY COD_SCRIPT)") == history);
    Check("cliente: historial de cuatro cambios intacto", await c.Text($"SELECT LIST(X) FROM (SELECT TRIM(TIPO_CAMBIO) || ':' || TRIM(COALESCE(HASH_ANTERIOR, '-')) || ':' || TRIM(COALESCE(HASH_RESULTANTE, '-')) X FROM DB_MIGRACIONES_OBJETOS WHERE NOMBRE_OBJETO = '{obj}' ORDER BY COD_MIGRACION)") == history);
    await Rejected("central: contenido histórico publicado inmutable", () => r.Exec($"UPDATE DB_SCRIPTS_MIGRACIONES_OBJETOS SET HASH_RESULTANTE = '{h2}' WHERE COD_SCRIPT = {s1}"));
}

static async Task<int> Script(Session r, string name) => int.Parse(await r.Text("INSERT INTO DB_SCRIPTS_MIGRACIONES (NOMBRE, COD_ENTORNO_ORIGEN, AUTOR_ID) VALUES (@n, (SELECT COD_ENTORNO FROM DB_ENTORNOS WHERE NOMBRE = 'DEV'), 'M55A') RETURNING COD_SCRIPT", ("@n", name)));
static async Task<(int Script, int Publication)> Publish(Session r, string op, string name)
{
    var script = await Script(r, name);
    await Detail(r, script, "M55A_OBJETO", "ALTA", null, Hash(name), 1);
    return (script, int.Parse(await r.Text("INSERT INTO DB_PUBLICACIONES_MIGRACIONES (ID_OPERACION, COD_SCRIPT, COD_ENTORNO_ORIGEN, AUTOR_ID) VALUES (@o, @s, (SELECT COD_ENTORNO FROM DB_ENTORNOS WHERE NOMBRE = 'DEV'), 'M55A') RETURNING COD_PUBLICACION", ("@o", op), ("@s", script))));
}
static async Task<(string Op, int Publication)> Confirmed()
{
    const string op = "28282828-2828-2828-2828-282828282828";
    await using var r = await Session.Open("MIG_REPOSITORIO");
    var existing = await r.Text($"SELECT COD_PUBLICACION FROM DB_PUBLICACIONES_MIGRACIONES WHERE ID_OPERACION = '{op}' AND ESTADO_CONSOLIDACION = 'PENDIENTE'");
    if (existing != "") return (op, int.Parse(existing));
    var (_, pub) = await Publish(r, op, "M55A-28-confirmada.sql");
    await Audit(r, pub, op, "1");
    await r.Tx.CommitAsync();
    return (op, pub);
}
static async Task<int> Consolidate(Session c, string op, int script, string name) => int.Parse(await c.Text("INSERT INTO DB_MIGRACIONES (ID_OPERACION, COD_SCRIPT_OFICIAL, NOMBRE_SCRIPT_OFICIAL, ORIGEN) VALUES (@o, @s, @n, 'DEV') RETURNING COD_MIGRACION", ("@o", op), ("@s", script), ("@n", name)));
static Task Detail(Session r, int script, string obj, string change, string? before, string? after, int order) => r.Exec("INSERT INTO DB_SCRIPTS_MIGRACIONES_OBJETOS (COD_SCRIPT, ORDEN_EJECUCION, TIPO_OBJETO, NOMBRE_OBJETO, TIPO_CAMBIO, HASH_OFICIAL_ANTERIOR, HASH_RESULTANTE, SQL_TEXT) VALUES (@s, @i, 'TABLE', @n, @c, @a, @b, 'M55A')", ("@s", script), ("@i", order), ("@n", obj), ("@c", change), ("@a", before), ("@b", after));
static Task LocalDetail(Session c, int migration, string obj, string change, string? before, string? after, int order) => c.Exec("INSERT INTO DB_MIGRACIONES_OBJETOS (COD_MIGRACION, ORDEN_EJECUCION, TIPO_OBJETO, NOMBRE_OBJETO, TIPO_CAMBIO, HASH_ANTERIOR, HASH_RESULTANTE) VALUES (@s, @i, 'TABLE', @n, @c, @a, @b)", ("@s", migration), ("@i", order), ("@n", obj), ("@c", change), ("@a", before), ("@b", after));
// Literal y no parámetro: el driver convertiría el texto a entero antes de que lo evalúe el servidor.
static Task Audit(Session r, int pub, string op, string id) => r.Exec($"INSERT INTO DB_PUBLICACIONES_AUDITORIAS (COD_PUBLICACION, ID_OPERACION, ID_AUDITORIA_ORIGEN) VALUES (@p, @o, '{id}')", ("@p", pub), ("@o", op));
static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
static Task<string> Type(Session s, string column)
{
    var p = column.Split('.');
    return s.Text($@"SELECT CASE F.RDB$FIELD_TYPE WHEN 8 THEN 'INTEGER' WHEN 14 THEN 'CHAR' WHEN 37 THEN 'VARCHAR' WHEN 261 THEN 'BLOB' ELSE F.RDB$FIELD_TYPE END
        || COALESCE('(' || F.RDB$CHARACTER_LENGTH || ')', '') || COALESCE(' ' || TRIM(C.RDB$CHARACTER_SET_NAME), '')
        FROM RDB$RELATION_FIELDS R JOIN RDB$FIELDS F ON F.RDB$FIELD_NAME = R.RDB$FIELD_SOURCE
        LEFT JOIN RDB$CHARACTER_SETS C ON C.RDB$CHARACTER_SET_ID = F.RDB$CHARACTER_SET_ID
        WHERE R.RDB$RELATION_NAME = '{p[0]}' AND R.RDB$FIELD_NAME = '{p[1]}'");
}
static async Task<string> Residue()
{
    await using var r = await Session.Open("MIG_REPOSITORIO");
    await using var c = await Session.Open("MIG_DEV");
    var central = new[] { "DB_SCRIPTS_MIGRACIONES", "DB_SCRIPTS_MIGRACIONES_OBJETOS", "DB_PUBLICACIONES_MIGRACIONES", "DB_PUBLICACIONES_AUDITORIAS", "DB_HASHES_OBJETOS" };
    var client = new[] { "DB_MIGRACIONES", "DB_MIGRACIONES_OBJETOS", "DB_MIGRACIONES_AUDITORIAS", "DB_HASHES_OBJETOS", "DB_AUDITORIA_CAMBIOS", "RDB$RELATIONS" };
    var parts = new List<string>();
    foreach (var t in central) parts.Add(await r.Text($"SELECT COUNT(*) FROM {t}"));
    foreach (var t in client) parts.Add(await c.Text($"SELECT COUNT(*) FROM {t}"));
    return string.Join("|", parts);
}

static string Short(string s) => s.Split(' ')[0];
static async Task<string> Observe(Func<Task> action) { try { await action(); return "PERMITIDO"; } catch (FbException ex) { return $"RECHAZADO {ex.SQLSTATE} {ex.Message.ReplaceLineEndings(" / ")}"; } }
void Check(string label, bool ok) { if (!ok) unmet++; Console.WriteLine($"  {(ok ? "CUMPLE   " : "NO CUMPLE")} {label}"); }
async Task Rejected(string label, Func<Task> action, string expected = "") { var r = await Observe(action); Check($"{label} -> {r}", r != "PERMITIDO" && r.Contains(expected)); }
async Task Allowed(string label, Func<Task> action) { var r = await Observe(action); Check($"{label} -> {r}", r == "PERMITIDO"); }

sealed class Session : IAsyncDisposable
{
    FbConnection connection = null!;
    public FbTransaction Tx = null!;
    public static async Task<Session> Open(string alias)
    {
        if (alias is not ("MIG_REPOSITORIO" or "MIG_DEV" or "MIG_PROD_A" or "MIG_PROD_B")) throw new InvalidOperationException("Destino no autorizado.");
        var path = Path.Combine(Directory.GetCurrentDirectory(), "database", alias + ".FDB");
        if (!File.Exists(path)) throw new InvalidOperationException($"No existe {alias}; ejecutar desde la raíz del repositorio.");
        static string Env(string a, string b) => Environment.GetEnvironmentVariable(a) ?? Environment.GetEnvironmentVariable(b) ?? throw new InvalidOperationException($"Falta {a}.");
        var s = new Session
        {
            connection = new FbConnection(new FbConnectionStringBuilder
            {
                DataSource = "localhost", Database = path, UserID = Env("FIREBIRD_USER", "FB_USER"),
                Password = Env("FIREBIRD_PASSWORD", "FB_PASSWORD"), Charset = "UTF8", Dialect = 3, Pooling = false
            }.ToString())
        };
        await s.connection.OpenAsync();
        s.Tx = await s.connection.BeginTransactionAsync();
        return s;
    }
    FbCommand Command(string sql, (string, object?)[] p)
    {
        var cmd = new FbCommand(sql, connection, Tx);
        foreach (var (n, v) in p) cmd.Parameters.AddWithValue(n, v ?? DBNull.Value);
        return cmd;
    }
    public async Task Exec(string sql, params (string, object?)[] p) { await using var cmd = Command(sql, p); await cmd.ExecuteNonQueryAsync(); }
    public async Task<string> Text(string sql, params (string, object?)[] p) { await using var cmd = Command(sql, p); return Convert.ToString(await cmd.ExecuteScalarAsync()) ?? ""; }
    public async Task<long> Count(string sql, params (string, object?)[] p) => long.Parse(await Text(sql, p));
    public async ValueTask DisposeAsync() => await connection.DisposeAsync();
}
