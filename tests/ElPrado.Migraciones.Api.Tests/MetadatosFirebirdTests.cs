using ElPrado.Migraciones.HashTool;
using FirebirdSql.Data.FirebirdClient;
using Xunit;
using Xunit.Abstractions;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class MetadatosFirebirdTests
{
    private readonly ITestOutputHelper salida;

    public MetadatosFirebirdTests(ITestOutputHelper salida) => this.salida = salida;

    [Fact]
    public void Excepciones_conservan_mensaje_y_distinguen_cambio_rollback_y_ausencia()
    {
        var directorio = Environment.GetEnvironmentVariable("MIG_TEST_FIXTURE_DIR");
        if (string.IsNullOrEmpty(directorio)) return;
        var usuario = Environment.GetEnvironmentVariable("FB_USER") ?? throw new InvalidOperationException("Falta FB_USER");
        var clave = Environment.GetEnvironmentVariable("FB_PASSWORD") ?? throw new InvalidOperationException("Falta FB_PASSWORD");
        var conexiones = new List<FbConnection>();
        const string nombre = "Z_EX_METADATOS_PRUEBA";
        const string auxiliar = "Z_EX_DESPLAZAR_ID";
        var mensaje = "Mensaje ISO8859_1: " + new string('á', 300);
        try
        {
            foreach (var archivo in new[] { "independiente-a.fdb", "independiente-b.fdb", "restaurada.fdb" })
            {
                var cadena = new FbConnectionStringBuilder
                {
                    DataSource = "localhost", Database = Path.Combine(directorio, archivo),
                    UserID = usuario, Password = clave, Charset = "UTF8", Pooling = false
                };
                var conexion = new FbConnection(cadena.ToString());
                conexion.Open();
                conexiones.Add(conexion);
                Assert.Null(Hash(conexion, null, nombre));
                Assert.Equal(0, NumeroExcepciones(conexion, nombre));
                Assert.Equal(0, NumeroExcepciones(conexion, auxiliar));
            }

            foreach (var (conexion, indice) in conexiones.Select((c, i) => (c, i)))
            {
                using var tx = conexion.BeginTransaction();
                if (indice == 1) Ejecutar(conexion, tx, $"CREATE EXCEPTION {auxiliar} 'temporal'");
                Ejecutar(conexion, tx, $"CREATE EXCEPTION {nombre} '{mensaje}'");
                tx.Commit();
            }
            var hashes = conexiones.Select(c => Hash(c, null, nombre)).ToArray();
            Assert.NotNull(hashes[0]);
            Assert.All(hashes, h => Assert.Equal(hashes[0], h));
            var esperado = CanonicalizadorMetadatos.CalcularSha256(new[]
            {
                new ElementoCanonico("OBJETO", "", "TIPO", "EXCEPTION"),
                new ElementoCanonico("OBJETO", "", "NOMBRE", nombre),
                new ElementoCanonico("OBJETO", "", "MENSAJE", mensaje)
            });
            Assert.Equal(esperado, hashes[0]);
            var ids = conexiones.Select(c => IdExcepcion(c, nombre)).ToArray();
            Assert.NotEqual(ids[0], ids[1]);
            salida.WriteLine($"Hash CM1: {hashes[0]}; IDs internos: {string.Join(", ", ids)}");

            using (var tx = conexiones[0].BeginTransaction())
            {
                Ejecutar(conexiones[0], tx, $"ALTER EXCEPTION {nombre} 'mensaje modificado'");
                Assert.NotEqual(hashes[0], Hash(conexiones[0], tx, nombre));
                tx.Rollback();
            }
            Assert.Equal(hashes[0], Hash(conexiones[0], null, nombre));
            foreach (var conexion in conexiones)
            {
                using var tx = conexion.BeginTransaction();
                Ejecutar(conexion, tx, $"DROP EXCEPTION {nombre}");
                if (NumeroExcepciones(conexion, auxiliar, tx) > 0) Ejecutar(conexion, tx, $"DROP EXCEPTION {auxiliar}");
                tx.Commit();
                Assert.Null(Hash(conexion, null, nombre));
            }
        }
        finally
        {
            foreach (var conexion in conexiones) conexion.Dispose();
        }
    }

    [Fact]
    public void Secuencias_ignoran_valor_corriente_y_detectan_cambio_de_incremento()
    {
        var directorio = Environment.GetEnvironmentVariable("MIG_TEST_FIXTURE_DIR");
        if (string.IsNullOrEmpty(directorio)) return;
        var usuario = Environment.GetEnvironmentVariable("FB_USER") ?? throw new InvalidOperationException("Falta FB_USER");
        var clave = Environment.GetEnvironmentVariable("FB_PASSWORD") ?? throw new InvalidOperationException("Falta FB_PASSWORD");
        const string nombre = "Z_SEQ_METADATOS_PRUEBA";
        const string auxiliar = "Z_SEQ_DESPLAZAR_ID";
        var conexiones = new List<FbConnection>();
        try
        {
            foreach (var archivo in new[] { "independiente-a.fdb", "independiente-b.fdb", "restaurada.fdb" })
            {
                var cadena = new FbConnectionStringBuilder
                {
                    DataSource = "localhost", Database = Path.Combine(directorio, archivo),
                    UserID = usuario, Password = clave, Charset = "UTF8", Pooling = false
                };
                var conexion = new FbConnection(cadena.ToString());
                conexion.Open();
                conexiones.Add(conexion);
                Assert.Null(Hash(conexion, null, nombre, "SEQUENCE"));
            }
            foreach (var (conexion, indice) in conexiones.Select((c, i) => (c, i)))
            {
                using var tx = conexion.BeginTransaction();
                if (indice == 1) Ejecutar(conexion, tx, $"CREATE SEQUENCE {auxiliar}");
                Ejecutar(conexion, tx, $"CREATE SEQUENCE {nombre} START WITH 12 INCREMENT BY 3");
                tx.Commit();
            }
            var hashes = conexiones.Select(c => Hash(c, null, nombre, "SEQUENCE")).ToArray();
            Assert.NotNull(hashes[0]);
            Assert.All(hashes, h => Assert.Equal(hashes[0], h));
            Assert.Equal(CanonicalizadorMetadatos.CalcularSha256(new[]
            {
                new ElementoCanonico("OBJETO", "", "TIPO", "SEQUENCE"),
                new ElementoCanonico("OBJETO", "", "NOMBRE", nombre),
                new ElementoCanonico("OBJETO", "", "INICIAL", "12"),
                new ElementoCanonico("OBJETO", "", "INCREMENTO", "3")
            }), hashes[0]);
            var ids = conexiones.Select(c => IdSecuencia(c, nombre)).ToArray();
            Assert.NotEqual(ids[0], ids[1]);
            using (var cmd = new FbCommand($"SELECT GEN_ID({nombre}, 42) FROM RDB$DATABASE", conexiones[0])) cmd.ExecuteScalar();
            Assert.Equal(hashes[0], Hash(conexiones[0], null, nombre, "SEQUENCE"));
            using (var tx = conexiones[0].BeginTransaction())
            {
                Ejecutar(conexiones[0], tx, $"ALTER SEQUENCE {nombre} RESTART INCREMENT BY 7");
                Assert.NotEqual(hashes[0], Hash(conexiones[0], tx, nombre, "SEQUENCE"));
                tx.Rollback();
            }
            Assert.Equal(hashes[0], Hash(conexiones[0], null, nombre, "SEQUENCE"));
            salida.WriteLine($"Hash CM1: {hashes[0]}; IDs internos: {string.Join(", ", ids)}");
            foreach (var (conexion, indice) in conexiones.Select((c, i) => (c, i)))
            {
                using var tx = conexion.BeginTransaction();
                Ejecutar(conexion, tx, $"DROP SEQUENCE {nombre}");
                if (indice == 1) Ejecutar(conexion, tx, $"DROP SEQUENCE {auxiliar}");
                tx.Commit();
                Assert.Null(Hash(conexion, null, nombre, "SEQUENCE"));
            }
        }
        finally
        {
            foreach (var conexion in conexiones) conexion.Dispose();
        }
    }

    [Fact]
    public void Dominios_detectan_cambios_de_tipo_default_validacion_y_nulabilidad()
    {
        var directorio = Environment.GetEnvironmentVariable("MIG_TEST_FIXTURE_DIR");
        if (string.IsNullOrEmpty(directorio)) return;
        var usuario = Environment.GetEnvironmentVariable("FB_USER") ?? throw new InvalidOperationException("Falta FB_USER");
        var clave = Environment.GetEnvironmentVariable("FB_PASSWORD") ?? throw new InvalidOperationException("Falta FB_PASSWORD");
        const string nombre = "Z_DM_METADATOS_PRUEBA";
        var conexiones = new List<FbConnection>();
        try
        {
            foreach (var archivo in new[] { "independiente-a.fdb", "independiente-b.fdb", "restaurada.fdb" })
            {
                var cadena = new FbConnectionStringBuilder
                {
                    DataSource = "localhost", Database = Path.Combine(directorio, archivo),
                    UserID = usuario, Password = clave, Charset = "UTF8", Pooling = false
                };
                var conexion = new FbConnection(cadena.ToString());
                conexion.Open();
                conexiones.Add(conexion);
                Assert.Null(Hash(conexion, null, nombre, "DOMAIN"));
                using var tx = conexion.BeginTransaction();
                Ejecutar(conexion, tx, $"CREATE DOMAIN {nombre} AS VARCHAR(30) CHARACTER SET ISO8859_1 DEFAULT 'á' NOT NULL CHECK (VALUE <> '') COLLATE ES_ES");
                tx.Commit();
            }
            var hashes = conexiones.Select(c => Hash(c, null, nombre, "DOMAIN")).ToArray();
            Assert.NotNull(hashes[0]);
            Assert.All(hashes, h => Assert.Equal(hashes[0], h));
            var elementos = Elementos(conexiones[0], null, nombre, "DOMAIN");
            Assert.Equal("ISO8859_1", elementos.Single(e => e.Propiedad == "CHARSET").Valor);
            Assert.Equal("ES_ES", elementos.Single(e => e.Propiedad == "COLLATION").Valor);
            Assert.Equal("30", elementos.Single(e => e.Propiedad == "CARACTERES").Valor);
            Assert.Contains("á", elementos.Single(e => e.Propiedad == "DEFAULT").Valor);
            foreach (var cambio in new[]
            {
                $"ALTER DOMAIN {nombre} SET DEFAULT 'otro'",
                $"ALTER DOMAIN {nombre} DROP CONSTRAINT",
                $"ALTER DOMAIN {nombre} DROP NOT NULL",
                $"ALTER DOMAIN {nombre} TYPE VARCHAR(40)"
            })
            {
                using var tx = conexiones[0].BeginTransaction();
                Ejecutar(conexiones[0], tx, cambio);
                Assert.NotEqual(hashes[0], Hash(conexiones[0], tx, nombre, "DOMAIN"));
                tx.Rollback();
                Assert.Equal(hashes[0], Hash(conexiones[0], null, nombre, "DOMAIN"));
            }
            void Reemplazar(string definicion)
            {
                using (var tx = conexiones[0].BeginTransaction())
                {
                    Ejecutar(conexiones[0], tx, $"DROP DOMAIN {nombre}");
                    tx.Commit();
                }
                using var nueva = conexiones[0].BeginTransaction();
                Ejecutar(conexiones[0], nueva, $"CREATE DOMAIN {nombre} AS {definicion}");
                nueva.Commit();
            }
            Reemplazar("VARCHAR(30) CHARACTER SET ISO8859_1 DEFAULT 'á' NOT NULL CHECK (VALUE <> '') COLLATE EN_US");
            Assert.NotEqual(hashes[0], Hash(conexiones[0], null, nombre, "DOMAIN"));
            Assert.Equal("EN_US", Elementos(conexiones[0], null, nombre, "DOMAIN").Single(e => e.Propiedad == "COLLATION").Valor);
            Reemplazar("VARCHAR(30) CHARACTER SET ISO8859_1");
            var hashIso = Hash(conexiones[0], null, nombre, "DOMAIN");
            Reemplazar("VARCHAR(30) CHARACTER SET UTF8");
            Assert.NotEqual(hashIso, Hash(conexiones[0], null, nombre, "DOMAIN"));
            Assert.Equal("UTF8", Elementos(conexiones[0], null, nombre, "DOMAIN").Single(e => e.Propiedad == "CHARSET").Valor);
            Reemplazar("NUMERIC(15,2)");
            var hashNumerico = Hash(conexiones[0], null, nombre, "DOMAIN");
            var numerico = Elementos(conexiones[0], null, nombre, "DOMAIN");
            Assert.Equal("15", numerico.Single(e => e.Propiedad == "PRECISION").Valor);
            Assert.Equal("-2", numerico.Single(e => e.Propiedad == "ESCALA").Valor);
            Reemplazar("NUMERIC(14,2)");
            Assert.NotEqual(hashNumerico, Hash(conexiones[0], null, nombre, "DOMAIN"));
            Reemplazar("NUMERIC(15,3)");
            Assert.NotEqual(hashNumerico, Hash(conexiones[0], null, nombre, "DOMAIN"));
            Assert.Equal("-3", Elementos(conexiones[0], null, nombre, "DOMAIN").Single(e => e.Propiedad == "ESCALA").Valor);
            Reemplazar("INTEGER[1:4]");
            var hashArray = Hash(conexiones[0], null, nombre, "DOMAIN");
            Assert.Equal("4", Elementos(conexiones[0], null, nombre, "DOMAIN").Single(e => e.Propiedad == "SUPERIOR").Valor);
            Reemplazar("INTEGER[1:5]");
            Assert.NotEqual(hashArray, Hash(conexiones[0], null, nombre, "DOMAIN"));
            salida.WriteLine($"Hash CM1 dominio: {hashes[0]}");
            foreach (var conexion in conexiones)
            {
                using var tx = conexion.BeginTransaction();
                Ejecutar(conexion, tx, $"DROP DOMAIN {nombre}");
                tx.Commit();
                Assert.Null(Hash(conexion, null, nombre, "DOMAIN"));
            }
        }
        finally
        {
            foreach (var conexion in conexiones) conexion.Dispose();
        }
    }

    [Fact]
    public void Triggers_preservan_fuentes_largas_y_normalizan_saltos()
    {
        var directorio = Environment.GetEnvironmentVariable("MIG_TEST_FIXTURE_DIR");
        if (string.IsNullOrEmpty(directorio)) return;
        var usuario = Environment.GetEnvironmentVariable("FB_USER") ?? throw new InvalidOperationException("Falta FB_USER");
        var clave = Environment.GetEnvironmentVariable("FB_PASSWORD") ?? throw new InvalidOperationException("Falta FB_PASSWORD");
        const string nombre = "Z_TR_METADATOS_PRUEBA";
        var conexiones = new List<FbConnection>();
        var cuerpo = "AS\nBEGIN\n/* á " + new string('x', 35000) + " */\nEND";
        try
        {
            foreach (var archivo in new[] { "independiente-a.fdb", "independiente-b.fdb", "restaurada.fdb" })
            {
                var cadena = new FbConnectionStringBuilder
                {
                    DataSource = "localhost", Database = Path.Combine(directorio, archivo),
                    UserID = usuario, Password = clave, Charset = "UTF8", Pooling = false
                };
                var conexion = new FbConnection(cadena.ToString());
                conexion.Open();
                conexiones.Add(conexion);
                Assert.Null(Hash(conexion, null, nombre, "TRIGGER"));
                var fuente = archivo == "independiente-b.fdb" ? cuerpo.Replace("\n", "\r\n") : cuerpo;
                using var tx = conexion.BeginTransaction();
                Ejecutar(conexion, tx, $"CREATE TRIGGER {nombre} FOR CLIENTES ACTIVE BEFORE INSERT POSITION 0 {fuente}");
                tx.Commit();
            }
            var hashes = conexiones.Select(c => Hash(c, null, nombre, "TRIGGER")).ToArray();
            Assert.NotNull(hashes[0]);
            Assert.All(hashes, h => Assert.Equal(hashes[0], h));
            var elementos = Elementos(conexiones[0], null, nombre, "TRIGGER");
            var fuenteLeida = elementos.Single(e => e.Propiedad == "FUENTE").Valor;
            Assert.NotNull(fuenteLeida);
            Assert.Contains("á", fuenteLeida);
            Assert.True(fuenteLeida.Length > 35000);
            Assert.Equal("CLIENTES", elementos.Single(e => e.Propiedad == "TABLA").Valor);
            foreach (var cambio in new[]
            {
                $"ALTER TRIGGER {nombre} INACTIVE",
                $"ALTER TRIGGER {nombre} POSITION 1",
                $"ALTER TRIGGER {nombre} BEFORE UPDATE",
                $"ALTER TRIGGER {nombre} AS BEGIN /* cambio */ END"
            })
            {
                using var tx = conexiones[0].BeginTransaction();
                Ejecutar(conexiones[0], tx, cambio);
                Assert.NotEqual(hashes[0], Hash(conexiones[0], tx, nombre, "TRIGGER"));
                tx.Rollback();
                Assert.Equal(hashes[0], Hash(conexiones[0], null, nombre, "TRIGGER"));
            }
            using (var tx = conexiones[0].BeginTransaction())
            {
                Ejecutar(conexiones[0], tx, $"DROP TRIGGER {nombre}");
                tx.Commit();
            }
            using (var tx = conexiones[0].BeginTransaction())
            {
                Ejecutar(conexiones[0], tx, $"CREATE TRIGGER {nombre} FOR PRODUCTOS ACTIVE BEFORE INSERT POSITION 0 {cuerpo}");
                tx.Commit();
            }
            var diferenteRelacion = Elementos(conexiones[0], null, nombre, "TRIGGER");
            Assert.Equal(fuenteLeida, diferenteRelacion.Single(e => e.Propiedad == "FUENTE").Valor);
            Assert.Equal("PRODUCTOS", diferenteRelacion.Single(e => e.Propiedad == "TABLA").Valor);
            Assert.NotEqual(hashes[0], Hash(conexiones[0], null, nombre, "TRIGGER"));
            salida.WriteLine($"Hash CM1 trigger: {hashes[0]}");
            foreach (var conexion in conexiones)
            {
                using var tx = conexion.BeginTransaction();
                Ejecutar(conexion, tx, $"DROP TRIGGER {nombre}");
                tx.Commit();
                Assert.Null(Hash(conexion, null, nombre, "TRIGGER"));
            }
        }
        finally
        {
            foreach (var conexion in conexiones) conexion.Dispose();
        }
    }

    [Fact]
    public void Indices_conservan_segmentos_y_expresion_pero_no_estadisticas()
    {
        var directorio = Environment.GetEnvironmentVariable("MIG_TEST_FIXTURE_DIR");
        if (string.IsNullOrEmpty(directorio)) return;
        var usuario = Environment.GetEnvironmentVariable("FB_USER") ?? throw new InvalidOperationException("Falta FB_USER");
        var clave = Environment.GetEnvironmentVariable("FB_PASSWORD") ?? throw new InvalidOperationException("Falta FB_PASSWORD");
        const string nombre = "Z_IX_METADATOS_PRUEBA";
        var conexiones = new List<FbConnection>();
        try
        {
            foreach (var archivo in new[] { "independiente-a.fdb", "independiente-b.fdb", "restaurada.fdb" })
            {
                var cadena = new FbConnectionStringBuilder
                {
                    DataSource = "localhost", Database = Path.Combine(directorio, archivo),
                    UserID = usuario, Password = clave, Charset = "UTF8", Pooling = false
                };
                var conexion = new FbConnection(cadena.ToString());
                conexion.Open();
                conexiones.Add(conexion);
                Assert.Null(Hash(conexion, null, nombre, "INDEX"));
                using var tx = conexion.BeginTransaction();
                if (archivo == "independiente-b.fdb") Ejecutar(conexion, tx, "CREATE INDEX Z_IX_DESPLAZAR_ID ON CLIENTES (ACTIVO)");
                Ejecutar(conexion, tx, $"CREATE INDEX {nombre} ON CLIENTES (NOMBRE, CUIT)");
                tx.Commit();
            }
            var hashes = conexiones.Select(c => Hash(c, null, nombre, "INDEX")).ToArray();
            Assert.NotNull(hashes[0]);
            Assert.All(hashes, h => Assert.Equal(hashes[0], h));
            int IdIndice(FbConnection c)
            {
                using var cmd = new FbCommand("SELECT RDB$INDEX_ID FROM RDB$INDICES WHERE RDB$INDEX_NAME = @nombre", c);
                cmd.Parameters.AddWithValue("nombre", nombre);
                return Convert.ToInt32(cmd.ExecuteScalar());
            }
            var ids = conexiones.Select(IdIndice).ToArray();
            Assert.NotEqual(ids[0], ids[1]);
            var segmentos = Elementos(conexiones[0], null, nombre, "INDEX").Where(e => e.Seccion == "SEGMENTO").OrderBy(e => e.Clave).ToArray();
            Assert.Equal(new[] { "NOMBRE", "CUIT" }, segmentos.Select(e => e.Valor));
            using (var tx = conexiones[0].BeginTransaction())
            {
                Ejecutar(conexiones[0], tx, $"SET STATISTICS INDEX {nombre}");
                tx.Commit();
            }
            Assert.Equal(hashes[0], Hash(conexiones[0], null, nombre, "INDEX"));
            using (var tx = conexiones[0].BeginTransaction())
            {
                Ejecutar(conexiones[0], tx, $"ALTER INDEX {nombre} INACTIVE");
                Assert.NotEqual(hashes[0], Hash(conexiones[0], tx, nombre, "INDEX"));
                tx.Rollback();
            }
            Assert.Equal(hashes[0], Hash(conexiones[0], null, nombre, "INDEX"));
            void Reemplazar(string definicion)
            {
                using (var tx = conexiones[0].BeginTransaction())
                {
                    Ejecutar(conexiones[0], tx, $"DROP INDEX {nombre}");
                    tx.Commit();
                }
                using var nueva = conexiones[0].BeginTransaction();
                Ejecutar(conexiones[0], nueva, definicion);
                nueva.Commit();
            }
            Reemplazar($"CREATE INDEX {nombre} ON CLIENTES (CUIT, NOMBRE)");
            Assert.NotEqual(hashes[0], Hash(conexiones[0], null, nombre, "INDEX"));
            Reemplazar($"CREATE UNIQUE INDEX {nombre} ON CLIENTES (NOMBRE, CUIT)");
            Assert.NotEqual(hashes[0], Hash(conexiones[0], null, nombre, "INDEX"));
            Reemplazar($"CREATE DESCENDING INDEX {nombre} ON CLIENTES (NOMBRE, CUIT)");
            Assert.NotEqual(hashes[0], Hash(conexiones[0], null, nombre, "INDEX"));
            Reemplazar($"CREATE INDEX {nombre} ON CLIENTES COMPUTED BY (UPPER(NOMBRE))");
            var expresion = Elementos(conexiones[0], null, nombre, "INDEX");
            Assert.Contains("UPPER", expresion.Single(e => e.Propiedad == "EXPRESION").Valor);
            var hashExpresion = Hash(conexiones[0], null, nombre, "INDEX");
            Reemplazar($"CREATE INDEX {nombre} ON CLIENTES COMPUTED BY (LOWER(NOMBRE))");
            Assert.NotEqual(hashExpresion, Hash(conexiones[0], null, nombre, "INDEX"));
            salida.WriteLine($"Hash CM1 índice: {hashes[0]}; expresión: {hashExpresion}; IDs: {string.Join(", ", ids)}");
            foreach (var (conexion, indice) in conexiones.Select((c, i) => (c, i)))
            {
                using var tx = conexion.BeginTransaction();
                Ejecutar(conexion, tx, $"DROP INDEX {nombre}");
                if (indice == 1) Ejecutar(conexion, tx, "DROP INDEX Z_IX_DESPLAZAR_ID");
                tx.Commit();
                Assert.Null(Hash(conexion, null, nombre, "INDEX"));
            }
        }
        finally
        {
            foreach (var conexion in conexiones) conexion.Dispose();
        }
    }

    [Fact]
    public void Vistas_preservan_orden_y_fuente_sin_identificadores_generados()
    {
        var directorio = Environment.GetEnvironmentVariable("MIG_TEST_FIXTURE_DIR");
        if (string.IsNullOrEmpty(directorio)) return;
        var usuario = Environment.GetEnvironmentVariable("FB_USER") ?? throw new InvalidOperationException("Falta FB_USER");
        var clave = Environment.GetEnvironmentVariable("FB_PASSWORD") ?? throw new InvalidOperationException("Falta FB_PASSWORD");
        const string nombre = "Z_VW_METADATOS_PRUEBA";
        const string auxiliar = "Z_TABLA_DESPLAZAR_CAMPO";
        var conexiones = new List<FbConnection>();
        var fuente = "SELECT C.NOMBRE, C.CUIT, CAST('á' AS VARCHAR(10) CHARACTER SET ISO8859_1) AS LETRA\nFROM CLIENTES C\n/* " + new string('x', 35000) + " */";
        try
        {
            foreach (var archivo in new[] { "independiente-a.fdb", "independiente-b.fdb", "restaurada.fdb" })
            {
                var cadena = new FbConnectionStringBuilder
                {
                    DataSource = "localhost", Database = Path.Combine(directorio, archivo),
                    UserID = usuario, Password = clave, Charset = "UTF8", Pooling = false
                };
                var conexion = new FbConnection(cadena.ToString());
                conexion.Open();
                conexiones.Add(conexion);
                Assert.Null(Hash(conexion, null, nombre, "VIEW"));
                using var tx = conexion.BeginTransaction();
                if (archivo == "independiente-b.fdb") Ejecutar(conexion, tx, $"CREATE TABLE {auxiliar} (ID INTEGER, NOMBRE VARCHAR(30))");
                var sql = archivo == "independiente-b.fdb" ? fuente.Replace("\n", "\r\n") : fuente;
                Ejecutar(conexion, tx, $"CREATE VIEW {nombre} AS {sql}");
                tx.Commit();
            }
            var hashes = conexiones.Select(c => Hash(c, null, nombre, "VIEW")).ToArray();
            Assert.NotNull(hashes[0]);
            Assert.All(hashes, h => Assert.Equal(hashes[0], h));
            var elementos = Elementos(conexiones[0], null, nombre, "VIEW");
            string FuenteGenerada(FbConnection c)
            {
                using var cmd = new FbCommand("SELECT TRIM(RDB$FIELD_SOURCE) FROM RDB$RELATION_FIELDS WHERE RDB$RELATION_NAME = @nombre AND RDB$FIELD_NAME = 'LETRA'", c);
                cmd.Parameters.AddWithValue("nombre", nombre);
                return Convert.ToString(cmd.ExecuteScalar())!;
            }
            var fuentes = conexiones.Select(FuenteGenerada).ToArray();
            Assert.NotEqual(fuentes[0], fuentes[1]);
            Assert.True(elementos.Single(e => e.Propiedad == "FUENTE").Valor!.Length > 35000);
            Assert.Contains("á", elementos.Single(e => e.Propiedad == "FUENTE").Valor);
            Assert.Equal("0", elementos.Single(e => e.Seccion == "COLUMNA" && e.Clave == "NOMBRE" && e.Propiedad == "POSICION").Valor);
            Assert.Equal("ISO8859_1", elementos.Single(e => e.Seccion == "COLUMNA" && e.Clave == "LETRA" && e.Propiedad == "CHARSET").Valor);
            using (var tx = conexiones[0].BeginTransaction())
            {
                Ejecutar(conexiones[0], tx, $"ALTER VIEW {nombre} AS SELECT C.CUIT, C.NOMBRE, CAST('á' AS VARCHAR(10) CHARACTER SET ISO8859_1) AS LETRA FROM CLIENTES C");
                Assert.NotEqual(hashes[0], Hash(conexiones[0], tx, nombre, "VIEW"));
                var cambiado = Elementos(conexiones[0], tx, nombre, "VIEW");
                Assert.Equal("1", cambiado.Single(e => e.Seccion == "COLUMNA" && e.Clave == "NOMBRE" && e.Propiedad == "POSICION").Valor);
                tx.Rollback();
            }
            Assert.Equal(hashes[0], Hash(conexiones[0], null, nombre, "VIEW"));
            salida.WriteLine($"Hash CM1 vista: {hashes[0]}; campos generados: {string.Join(", ", fuentes)}");
            foreach (var (conexion, indice) in conexiones.Select((c, i) => (c, i)))
            {
                using var tx = conexion.BeginTransaction();
                Ejecutar(conexion, tx, $"DROP VIEW {nombre}");
                if (indice == 1) Ejecutar(conexion, tx, $"DROP TABLE {auxiliar}");
                tx.Commit();
                Assert.Null(Hash(conexion, null, nombre, "VIEW"));
            }
        }
        finally
        {
            foreach (var conexion in conexiones) conexion.Dispose();
        }
    }

    [Fact]
    public void Procedimientos_conservan_parametros_y_fuente_sin_dominios_generados()
    {
        var directorio = Environment.GetEnvironmentVariable("MIG_TEST_FIXTURE_DIR");
        if (string.IsNullOrEmpty(directorio)) return;
        var usuario = Environment.GetEnvironmentVariable("FB_USER") ?? throw new InvalidOperationException("Falta FB_USER");
        var clave = Environment.GetEnvironmentVariable("FB_PASSWORD") ?? throw new InvalidOperationException("Falta FB_PASSWORD");
        const string nombre = "Z_SP_METADATOS_PRUEBA";
        const string auxiliar = "Z_TABLA_DESPLAZAR_PARAM";
        var conexiones = new List<FbConnection>();
        var firma = "(P_COD DM_CODIGO, P_TEXTO VARCHAR(20) CHARACTER SET ISO8859_1 DEFAULT 'á') RETURNS (O_TOTAL NUMERIC(15,2), O_TEXTO VARCHAR(30) CHARACTER SET UTF8)";
        var cuerpo = "AS\nBEGIN\n/* á " + new string('x', 35000) + " */\nO_TOTAL = 1; O_TEXTO = P_TEXTO; SUSPEND;\nEND";
        try
        {
            foreach (var archivo in new[] { "independiente-a.fdb", "independiente-b.fdb", "restaurada.fdb" })
            {
                var cadena = new FbConnectionStringBuilder
                {
                    DataSource = "localhost", Database = Path.Combine(directorio, archivo),
                    UserID = usuario, Password = clave, Charset = "UTF8", Pooling = false
                };
                var conexion = new FbConnection(cadena.ToString());
                conexion.Open();
                conexiones.Add(conexion);
                Assert.Null(Hash(conexion, null, nombre, "PROCEDURE"));
                using var tx = conexion.BeginTransaction();
                if (archivo == "independiente-b.fdb") Ejecutar(conexion, tx, $"CREATE TABLE {auxiliar} (ID INTEGER, NOMBRE VARCHAR(30))");
                var sql = archivo == "independiente-b.fdb" ? cuerpo.Replace("\n", "\r\n") : cuerpo;
                Ejecutar(conexion, tx, $"CREATE PROCEDURE {nombre} {firma} {sql}");
                tx.Commit();
            }
            var hashes = conexiones.Select(c => Hash(c, null, nombre, "PROCEDURE")).ToArray();
            Assert.NotNull(hashes[0]);
            Assert.All(hashes, h => Assert.Equal(hashes[0], h));
            var elementos = Elementos(conexiones[0], null, nombre, "PROCEDURE");
            Assert.True(elementos.Single(e => e.Propiedad == "FUENTE").Valor!.Length > 35000);
            Assert.Contains("á", elementos.Single(e => e.Propiedad == "FUENTE").Valor);
            Assert.Equal("DM_CODIGO", elementos.Single(e => e.Seccion == "PARAMETRO" && e.Clave == "0:0" && e.Propiedad == "DOMINIO").Valor);
            Assert.Null(elementos.Single(e => e.Seccion == "PARAMETRO" && e.Clave == "0:1" && e.Propiedad == "DOMINIO").Valor);
            Assert.Equal("ISO8859_1", elementos.Single(e => e.Seccion == "PARAMETRO" && e.Clave == "0:1" && e.Propiedad == "CHARSET").Valor);
            Assert.Equal("-2", elementos.Single(e => e.Seccion == "PARAMETRO" && e.Clave == "1:0" && e.Propiedad == "ESCALA").Valor);
            Assert.Equal("UTF8", elementos.Single(e => e.Seccion == "PARAMETRO" && e.Clave == "1:1" && e.Propiedad == "CHARSET").Valor);
            string FuenteGenerada(FbConnection c)
            {
                using var cmd = new FbCommand("SELECT TRIM(RDB$FIELD_SOURCE) FROM RDB$PROCEDURE_PARAMETERS WHERE RDB$PROCEDURE_NAME = @nombre AND RDB$PARAMETER_NAME = 'P_TEXTO'", c);
                cmd.Parameters.AddWithValue("nombre", nombre);
                return Convert.ToString(cmd.ExecuteScalar())!;
            }
            var fuentes = conexiones.Select(FuenteGenerada).ToArray();
            Assert.NotEqual(fuentes[0], fuentes[1]);
            using (var tx = conexiones[0].BeginTransaction())
            {
                Ejecutar(conexiones[0], tx, $"ALTER PROCEDURE {nombre} (P_TEXTO VARCHAR(40), P_COD DM_CODIGO) RETURNS (O_TOTAL NUMERIC(15,3)) AS BEGIN O_TOTAL = 2; SUSPEND; END");
                Assert.NotEqual(hashes[0], Hash(conexiones[0], tx, nombre, "PROCEDURE"));
                var cambiado = Elementos(conexiones[0], tx, nombre, "PROCEDURE");
                Assert.Equal("P_TEXTO", cambiado.Single(e => e.Seccion == "PARAMETRO" && e.Clave == "0:0" && e.Propiedad == "NOMBRE").Valor);
                Assert.Equal("-3", cambiado.Single(e => e.Seccion == "PARAMETRO" && e.Clave == "1:0" && e.Propiedad == "ESCALA").Valor);
                tx.Rollback();
            }
            Assert.Equal(hashes[0], Hash(conexiones[0], null, nombre, "PROCEDURE"));
            salida.WriteLine($"Hash CM1 procedimiento: {hashes[0]}; campos generados: {string.Join(", ", fuentes)}");
            foreach (var (conexion, indice) in conexiones.Select((c, i) => (c, i)))
            {
                using var tx = conexion.BeginTransaction();
                Ejecutar(conexion, tx, $"DROP PROCEDURE {nombre}");
                if (indice == 1) Ejecutar(conexion, tx, $"DROP TABLE {auxiliar}");
                tx.Commit();
                Assert.Null(Hash(conexion, null, nombre, "PROCEDURE"));
            }
        }
        finally
        {
            foreach (var conexion in conexiones) conexion.Dispose();
        }
    }

    [Fact]
    public void Columnas_de_tabla_conservan_tipos_defaults_y_calculadas()
    {
        var directorio = Environment.GetEnvironmentVariable("MIG_TEST_FIXTURE_DIR");
        if (string.IsNullOrEmpty(directorio)) return;
        var usuario = Environment.GetEnvironmentVariable("FB_USER") ?? throw new InvalidOperationException("Falta FB_USER");
        var clave = Environment.GetEnvironmentVariable("FB_PASSWORD") ?? throw new InvalidOperationException("Falta FB_PASSWORD");
        const string nombre = "Z_TAB_METADATOS_PRUEBA";
        const string auxiliar = "Z_TAB_DESPLAZAR_ID";
        var conexiones = new List<FbConnection>();
        try
        {
            foreach (var archivo in new[] { "independiente-a.fdb", "independiente-b.fdb", "restaurada.fdb" })
            {
                var cadena = new FbConnectionStringBuilder
                {
                    DataSource = "localhost", Database = Path.Combine(directorio, archivo),
                    UserID = usuario, Password = clave, Charset = "UTF8", Pooling = false
                };
                var conexion = new FbConnection(cadena.ToString());
                conexion.Open();
                conexiones.Add(conexion);
                Assert.Null(Hash(conexion, null, nombre, "TABLE"));
                using var tx = conexion.BeginTransaction();
                if (archivo == "independiente-b.fdb") Ejecutar(conexion, tx, $"CREATE TABLE {auxiliar} (ID INTEGER, NOMBRE VARCHAR(30))");
                Ejecutar(conexion, tx, $"CREATE TABLE {nombre} (ID INTEGER GENERATED BY DEFAULT AS IDENTITY, COD DM_CODIGO, NOMBRE VARCHAR(30) CHARACTER SET ISO8859_1 DEFAULT 'á' NOT NULL COLLATE ES_ES, PRECIO NUMERIC(15,2), CALC COMPUTED BY (PRECIO * 2))");
                tx.Commit();
            }
            var hashes = conexiones.Select(c => Hash(c, null, nombre, "TABLE")).ToArray();
            Assert.NotNull(hashes[0]);
            Assert.All(hashes, h => Assert.Equal(hashes[0], h));
            var elementos = Elementos(conexiones[0], null, nombre, "TABLE");
            string? Valor(string columna, string propiedad) => elementos.Single(e => e.Seccion == "COLUMNA" && e.Clave == columna && e.Propiedad == propiedad).Valor;
            Assert.Equal("DM_CODIGO", Valor("COD", "DOMINIO"));
            Assert.Null(Valor("NOMBRE", "DOMINIO"));
            Assert.Equal("ISO8859_1", Valor("NOMBRE", "CHARSET"));
            Assert.Equal("ES_ES", Valor("NOMBRE", "COLLATION"));
            Assert.Contains("á", Valor("NOMBRE", "DEFAULT"));
            Assert.Equal("-2", Valor("PRECIO", "ESCALA"));
            Assert.Contains("PRECIO", Valor("CALC", "COMPUTADA"));
            Assert.NotNull(Valor("ID", "IDENTIDAD"));
            string CampoInterno(FbConnection c)
            {
                using var cmd = new FbCommand("SELECT TRIM(RDB$FIELD_SOURCE) FROM RDB$RELATION_FIELDS WHERE RDB$RELATION_NAME = @nombre AND RDB$FIELD_NAME = 'NOMBRE'", c);
                cmd.Parameters.AddWithValue("nombre", nombre);
                return Convert.ToString(cmd.ExecuteScalar())!;
            }
            var campos = conexiones.Select(CampoInterno).ToArray();
            Assert.NotEqual(campos[0], campos[1]);
            foreach (var cambio in new[]
            {
                $"ALTER TABLE {nombre} ALTER NOMBRE SET DEFAULT 'otro'",
                $"ALTER TABLE {nombre} ALTER NOMBRE SET DEFAULT ''",
                $"ALTER TABLE {nombre} ALTER NOMBRE DROP DEFAULT",
                $"ALTER TABLE {nombre} ALTER NOMBRE DROP NOT NULL",
                $"ALTER TABLE {nombre} ALTER NOMBRE TYPE VARCHAR(40)",
                $"ALTER TABLE {nombre} ALTER PRECIO TYPE NUMERIC(16,2)",
                $"ALTER TABLE {nombre} ALTER PRECIO TYPE NUMERIC(15,1)",
                $"ALTER TABLE {nombre} ALTER CALC COMPUTED BY (PRECIO * 3)",
                $"ALTER TABLE {nombre} ALTER PRECIO POSITION 2"
            })
            {
                using var tx = conexiones[0].BeginTransaction();
                Ejecutar(conexiones[0], tx, cambio);
                Assert.NotEqual(hashes[0], Hash(conexiones[0], tx, nombre, "TABLE"));
                tx.Rollback();
                Assert.Equal(hashes[0], Hash(conexiones[0], null, nombre, "TABLE"));
            }
            using (var tx = conexiones[0].BeginTransaction())
            {
                Ejecutar(conexiones[0], tx, $"ALTER TABLE {nombre} ALTER NOMBRE SET DEFAULT ''");
                var vacio = Hash(conexiones[0], tx, nombre, "TABLE");
                tx.Rollback();
                using var sinDefault = conexiones[0].BeginTransaction();
                Ejecutar(conexiones[0], sinDefault, $"ALTER TABLE {nombre} ALTER NOMBRE DROP DEFAULT");
                Assert.NotEqual(vacio, Hash(conexiones[0], sinDefault, nombre, "TABLE"));
                sinDefault.Rollback();
            }
            void Reemplazar(string charset, string collation)
            {
                using (var tx = conexiones[0].BeginTransaction())
                {
                    Ejecutar(conexiones[0], tx, $"DROP TABLE {nombre}");
                    tx.Commit();
                }
                using var nueva = conexiones[0].BeginTransaction();
                Ejecutar(conexiones[0], nueva, $"CREATE TABLE {nombre} (ID INTEGER GENERATED BY DEFAULT AS IDENTITY, COD DM_CODIGO, NOMBRE VARCHAR(30) CHARACTER SET {charset} DEFAULT 'á' NOT NULL COLLATE {collation}, PRECIO NUMERIC(15,2), CALC COMPUTED BY (PRECIO * 2))");
                nueva.Commit();
            }
            Reemplazar("ISO8859_1", "EN_US");
            Assert.NotEqual(hashes[0], Hash(conexiones[0], null, nombre, "TABLE"));
            Assert.Equal("EN_US", Elementos(conexiones[0], null, nombre, "TABLE").Single(e => e.Seccion == "COLUMNA" && e.Clave == "NOMBRE" && e.Propiedad == "COLLATION").Valor);
            Reemplazar("UTF8", "UTF8");
            Assert.NotEqual(hashes[0], Hash(conexiones[0], null, nombre, "TABLE"));
            Assert.Equal("UTF8", Elementos(conexiones[0], null, nombre, "TABLE").Single(e => e.Seccion == "COLUMNA" && e.Clave == "NOMBRE" && e.Propiedad == "CHARSET").Valor);
            salida.WriteLine($"Hash CM1 columnas: {hashes[0]}; campos generados: {string.Join(", ", campos)}");
            foreach (var (conexion, indice) in conexiones.Select((c, i) => (c, i)))
            {
                using var tx = conexion.BeginTransaction();
                Ejecutar(conexion, tx, $"DROP TABLE {nombre}");
                if (indice == 1) Ejecutar(conexion, tx, $"DROP TABLE {auxiliar}");
                tx.Commit();
                Assert.Null(Hash(conexion, null, nombre, "TABLE"));
            }
        }
        finally
        {
            foreach (var conexion in conexiones) conexion.Dispose();
        }
    }

    [Fact]
    public void Constraints_preservan_claves_reglas_y_rechazan_nombres_ambiguos()
    {
        var directorio = Environment.GetEnvironmentVariable("MIG_TEST_FIXTURE_DIR");
        if (string.IsNullOrEmpty(directorio)) return;
        var usuario = Environment.GetEnvironmentVariable("FB_USER") ?? throw new InvalidOperationException("Falta FB_USER");
        var clave = Environment.GetEnvironmentVariable("FB_PASSWORD") ?? throw new InvalidOperationException("Falta FB_PASSWORD");
        const string padre = "Z_TAB_PADRE_PRUEBA";
        const string hija = "Z_TAB_HIJA_PRUEBA";
        const string auxiliar = "Z_TAB_ID_CONSTRAINT";
        var conexiones = new List<FbConnection>();
        string Definicion(string actualizacion = "CASCADE", string eliminacion = "SET NULL", string check = "C >= 0") =>
            $"CREATE TABLE {hija} (ID INTEGER, A INTEGER, B INTEGER, C INTEGER, D INTEGER, " +
            "CONSTRAINT PK_Z_HIJA PRIMARY KEY (ID), CONSTRAINT UQ_Z_HIJA UNIQUE (A, C), " +
            $"CONSTRAINT FK_Z_HIJA FOREIGN KEY (A, B) REFERENCES {padre} (A, B) ON UPDATE {actualizacion} ON DELETE {eliminacion}, " +
            $"CONSTRAINT FK_Z_HIJA_SIMPLE FOREIGN KEY (D) REFERENCES {padre} (C), " +
            $"CONSTRAINT CK_Z_HIJA CHECK ({check}))";
        try
        {
            foreach (var archivo in new[] { "independiente-a.fdb", "independiente-b.fdb", "restaurada.fdb" })
            {
                var cadena = new FbConnectionStringBuilder
                {
                    DataSource = "localhost", Database = Path.Combine(directorio, archivo),
                    UserID = usuario, Password = clave, Charset = "UTF8", Pooling = false
                };
                var conexion = new FbConnection(cadena.ToString());
                conexion.Open();
                conexiones.Add(conexion);
                Assert.Null(Hash(conexion, null, hija, "TABLE"));
                using var tx = conexion.BeginTransaction();
                if (archivo == "independiente-b.fdb") Ejecutar(conexion, tx, $"CREATE TABLE {auxiliar} (ID INTEGER)");
                Ejecutar(conexion, tx, $"CREATE TABLE {padre} (A INTEGER NOT NULL, B INTEGER NOT NULL, C INTEGER, CONSTRAINT PK_Z_PADRE PRIMARY KEY (A,B), CONSTRAINT UQ_Z_PADRE UNIQUE (C))");
                Ejecutar(conexion, tx, Definicion());
                tx.Commit();
            }
            var hashes = conexiones.Select(c => Hash(c, null, hija, "TABLE")).ToArray();
            Assert.NotNull(hashes[0]);
            Assert.All(hashes, h => Assert.Equal(hashes[0], h));
            var elementos = Elementos(conexiones[0], null, hija, "TABLE");
            string? Restriccion(string nombre, string propiedad) => elementos.Single(e => e.Seccion == "CONSTRAINT" && e.Clave == nombre && e.Propiedad == propiedad).Valor;
            Assert.Equal("PRIMARY KEY", Restriccion("PK_Z_HIJA", "TIPO"));
            Assert.Equal("UNIQUE", Restriccion("UQ_Z_HIJA", "TIPO"));
            Assert.Equal("FOREIGN KEY", Restriccion("FK_Z_HIJA", "TIPO"));
            Assert.Equal(padre, Restriccion("FK_Z_HIJA", "REFERENCIA_TABLA"));
            Assert.Equal("PK_Z_PADRE", Restriccion("FK_Z_HIJA", "REFERENCIA_CONSTRAINT"));
            Assert.Equal("CASCADE", Restriccion("FK_Z_HIJA", "REGLA_UPDATE"));
            Assert.Equal("SET NULL", Restriccion("FK_Z_HIJA", "REGLA_DELETE"));
            Assert.Equal("UQ_Z_PADRE", Restriccion("FK_Z_HIJA_SIMPLE", "REFERENCIA_CONSTRAINT"));
            Assert.Contains("C >= 0", Restriccion("CK_Z_HIJA", "EXPRESION"));
            Assert.Equal("A", elementos.Single(e => e.Seccion == "CONSTRAINT_SEGMENTO" && e.Clave == "FK_Z_HIJA:0" && e.Propiedad == "COLUMNA").Valor);
            Assert.Equal("B", elementos.Single(e => e.Seccion == "CONSTRAINT_SEGMENTO" && e.Clave == "FK_Z_HIJA:1" && e.Propiedad == "DESTINO").Valor);
            Assert.Equal("C", elementos.Single(e => e.Seccion == "CONSTRAINT_SEGMENTO" && e.Clave == "FK_Z_HIJA_SIMPLE:0" && e.Propiedad == "DESTINO").Valor);
            var elementosPadre = Elementos(conexiones[0], null, padre, "TABLE");
            Assert.Equal("B", elementosPadre.Single(e => e.Seccion == "CONSTRAINT_SEGMENTO" && e.Clave == "PK_Z_PADRE:1" && e.Propiedad == "COLUMNA").Valor);
            foreach (var constraint in new[] { "PK_Z_HIJA", "UQ_Z_HIJA", "FK_Z_HIJA", "FK_Z_HIJA_SIMPLE", "CK_Z_HIJA" })
            {
                using var tx = conexiones[0].BeginTransaction();
                Ejecutar(conexiones[0], tx, $"ALTER TABLE {hija} DROP CONSTRAINT {constraint}");
                Assert.NotEqual(hashes[0], Hash(conexiones[0], tx, hija, "TABLE"));
                tx.Rollback();
                Assert.Equal(hashes[0], Hash(conexiones[0], null, hija, "TABLE"));
            }
            foreach (var agregado in new[] { "CHECK (C < 100)", "CONSTRAINT INTEG_765432 CHECK (C < 100)" })
            {
                using var tx = conexiones[0].BeginTransaction();
                Ejecutar(conexiones[0], tx, $"ALTER TABLE {hija} ADD {agregado}");
                using (var inventario = new FbCommand("SELECT CLASIFICACION, MOTIVO FROM SPDB_LISTAR_OBJETOS_CANONICOS WHERE TIPO_OBJETO = 'TABLE' AND NOMBRE_OBJETO = @nombre", conexiones[0], tx))
                {
                    inventario.Parameters.AddWithValue("nombre", hija);
                    using var lector = inventario.ExecuteReader();
                    Assert.True(lector.Read());
                    Assert.Equal("NO_SOPORTADO", lector.GetString(0));
                    Assert.Contains("ambiguo", lector.GetString(1));
                }
                var error = Assert.Throws<FbException>(() => Hash(conexiones[0], tx, hija, "TABLE"));
                Assert.Contains("Constraint de origen ambiguo", error.Message);
                tx.Rollback();
            }
            void Reemplazar(string definicion)
            {
                using (var tx = conexiones[0].BeginTransaction())
                {
                    Ejecutar(conexiones[0], tx, $"DROP TABLE {hija}");
                    tx.Commit();
                }
                using var nueva = conexiones[0].BeginTransaction();
                Ejecutar(conexiones[0], nueva, definicion);
                nueva.Commit();
            }
            Reemplazar(Definicion("SET NULL", "SET NULL"));
            Assert.NotEqual(hashes[0], Hash(conexiones[0], null, hija, "TABLE"));
            Assert.Equal("SET NULL", Elementos(conexiones[0], null, hija, "TABLE").Single(e => e.Seccion == "CONSTRAINT" && e.Clave == "FK_Z_HIJA" && e.Propiedad == "REGLA_UPDATE").Valor);
            Reemplazar(Definicion("CASCADE", "CASCADE"));
            Assert.NotEqual(hashes[0], Hash(conexiones[0], null, hija, "TABLE"));
            Assert.Equal("CASCADE", Elementos(conexiones[0], null, hija, "TABLE").Single(e => e.Seccion == "CONSTRAINT" && e.Clave == "FK_Z_HIJA" && e.Propiedad == "REGLA_DELETE").Valor);
            Reemplazar(Definicion(check: "C > 0"));
            Assert.NotEqual(hashes[0], Hash(conexiones[0], null, hija, "TABLE"));
            salida.WriteLine($"Hash CM1 tabla con constraints: {hashes[0]}");
            foreach (var (conexion, indice) in conexiones.Select((c, i) => (c, i)))
            {
                using var tx = conexion.BeginTransaction();
                Ejecutar(conexion, tx, $"DROP TABLE {hija}");
                Ejecutar(conexion, tx, $"DROP TABLE {padre}");
                if (indice == 1) Ejecutar(conexion, tx, $"DROP TABLE {auxiliar}");
                tx.Commit();
                Assert.Null(Hash(conexion, null, hija, "TABLE"));
            }
        }
        finally
        {
            foreach (var conexion in conexiones) conexion.Dispose();
        }
    }

    [Fact]
    public void Comparacion_completa_de_las_tres_fixtures()
    {
        var directorio = Environment.GetEnvironmentVariable("MIG_TEST_FIXTURE_DIR");
        if (string.IsNullOrEmpty(directorio)) return;
        var usuario = Environment.GetEnvironmentVariable("FB_USER") ?? throw new InvalidOperationException("Falta FB_USER");
        var clave = Environment.GetEnvironmentVariable("FB_PASSWORD") ?? throw new InvalidOperationException("Falta FB_PASSWORD");
        var resultados = new List<SortedDictionary<string, string>>();
        foreach (var archivo in new[] { "independiente-a.fdb", "independiente-b.fdb", "restaurada.fdb" })
        {
            var cadena = new FbConnectionStringBuilder
            {
                DataSource = "localhost", Database = Path.Combine(directorio, archivo),
                UserID = usuario, Password = clave, Charset = "UTF8", Pooling = false
            };
            using var conexion = new FbConnection(cadena.ToString());
            conexion.Open();
            var objetos = new List<(string Tipo, string Nombre)>();
            using (var cmd = new FbCommand("SELECT TIPO_OBJETO, NOMBRE_OBJETO, CLASIFICACION FROM SPDB_LISTAR_OBJETOS_CANONICOS", conexion))
            using (var lector = cmd.ExecuteReader())
                while (lector.Read())
                {
                    var tipo = lector.GetString(0);
                    var nombre = lector.GetString(1);
                    var clasificacion = lector.GetString(2);
                    Assert.NotEqual("NO_SOPORTADO", clasificacion);
                    if (clasificacion == "SOPORTADO") objetos.Add((tipo, nombre));
                }
            var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var (tipo, nombre) in objetos)
            {
                var hash = Hash(conexion, null, nombre, tipo);
                Assert.NotNull(hash);
                hashes.Add($"{tipo}/{nombre}", hash);
            }
            resultados.Add(hashes);
        }
        Assert.Equal(25, resultados[0].Count);
        Assert.Equal(new[] { "DOMAIN", "EXCEPTION", "INDEX", "PROCEDURE", "SEQUENCE", "TABLE", "TRIGGER", "VIEW" },
            resultados[0].Keys.Select(k => k.Split('/')[0]).Distinct());
        foreach (var resultado in resultados.Skip(1))
        {
            Assert.Equal(resultados[0].Keys, resultado.Keys);
            foreach (var (objeto, hash) in resultados[0])
                Assert.True(hash == resultado[objeto], $"{objeto}: {hash} != {resultado[objeto]}");
        }
        foreach (var (objeto, hash) in resultados[0]) salida.WriteLine($"{objeto} {hash}");
    }

    [Fact]
    public void M55A17_ddl_directo_detecta_divergencia_y_preserva_hash_local()
    {
        var database = Environment.GetEnvironmentVariable("MIG_M55A17_DATABASE");
        if (string.IsNullOrEmpty(database)) return;
        var usuario = Environment.GetEnvironmentVariable("FIREBIRD_USER") ?? throw new InvalidOperationException("Falta FIREBIRD_USER");
        var clave = Environment.GetEnvironmentVariable("FIREBIRD_PASSWORD") ?? throw new InvalidOperationException("Falta FIREBIRD_PASSWORD");
        var ruta = Path.GetFullPath(database);
        Assert.EndsWith("MIG_DEV.FDB", ruta, StringComparison.OrdinalIgnoreCase);
        var databaseRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "database"));
        Assert.StartsWith(databaseRoot + Path.DirectorySeparatorChar, ruta,
            StringComparison.OrdinalIgnoreCase);

        var cadena = new FbConnectionStringBuilder
        {
            DataSource = "localhost", Database = ruta, UserID = usuario, Password = clave, Charset = "UTF8", Pooling = false
        };
        using var conexion = new FbConnection(cadena.ToString());
        conexion.Open();
        using var tx = conexion.BeginTransaction();
        using (var ddl = new FbCommand("CREATE TABLE M55A17_DIVERGENTE (ID INTEGER)", conexion, tx)) ddl.ExecuteNonQuery();
        var inicial = Assert.IsType<string>(Hash(conexion, tx, "M55A17_DIVERGENTE", "TABLE"));
        using (var registro = new FbCommand("INSERT INTO DB_HASHES_OBJETOS (TIPO_OBJETO, NOMBRE_OBJETO, HASH_LOCAL, HASH_ACTUAL, HASH_OFICIAL, EXISTE_ACTUAL, VERSION_CANONICALIZACION) VALUES ('TABLE', 'M55A17_DIVERGENTE', @hash, @hash, @hash, 1, 1)", conexion, tx))
        {
            registro.Parameters.AddWithValue("hash", inicial);
            registro.ExecuteNonQuery();
        }
        using (var ddl = new FbCommand("ALTER TABLE M55A17_DIVERGENTE ADD NOMBRE VARCHAR(20)", conexion, tx)) ddl.ExecuteNonQuery();
        var actual = Assert.IsType<string>(Hash(conexion, tx, "M55A17_DIVERGENTE", "TABLE"));
        Assert.NotEqual(inicial, actual);
        using (var consulta = new FbCommand("SELECT HASH_LOCAL, HASH_ACTUAL, HASH_OFICIAL FROM DB_HASHES_OBJETOS WHERE TIPO_OBJETO = 'TABLE' AND NOMBRE_OBJETO = 'M55A17_DIVERGENTE'", conexion, tx))
        using (var lector = consulta.ExecuteReader())
        {
            Assert.True(lector.Read());
            Assert.Equal(inicial, lector.GetString(0).Trim());
            Assert.Equal(inicial, lector.GetString(1).Trim());
            Assert.Equal(inicial, lector.GetString(2).Trim());
        }
        using (var ddl = new FbCommand("CREATE SEQUENCE M55A17_SECUENCIA", conexion, tx)) ddl.ExecuteNonQuery();
        var hashSecuencia = Assert.IsType<string>(Hash(conexion, tx, "M55A17_SECUENCIA", "SEQUENCE"));
        using (var valor = new FbCommand("SELECT GEN_ID(M55A17_SECUENCIA, 42) FROM RDB$DATABASE", conexion, tx)) valor.ExecuteScalar();
        Assert.Equal(hashSecuencia, Hash(conexion, tx, "M55A17_SECUENCIA", "SEQUENCE"));
        tx.Rollback();
    }

    [Fact]
    public void M55A18_clasifica_interno_excluido_soportado_y_ambiguo()
    {
        var database = Environment.GetEnvironmentVariable("MIG_M55A17_DATABASE");
        if (string.IsNullOrEmpty(database)) return;
        var ruta = Path.GetFullPath(database);
        Assert.EndsWith("MIG_DEV.FDB", ruta, StringComparison.OrdinalIgnoreCase);
        var cadena = new FbConnectionStringBuilder { DataSource = "localhost", Database = ruta,
            UserID = Environment.GetEnvironmentVariable("FIREBIRD_USER"), Password = Environment.GetEnvironmentVariable("FIREBIRD_PASSWORD"), Charset = "UTF8", Pooling = false };
        using var conexion = new FbConnection(cadena.ToString());
        conexion.Open();
        using var tx = conexion.BeginTransaction();
        foreach (var sentencia in new[]
        {
            "CREATE TABLE M55A18_SOPORTADO (ID INTEGER)",
            "CREATE TABLE M55A18_EXCLUIDA (ID INTEGER)",
            "CREATE TABLE M55A18_AMBIGUA (ID INTEGER, C INTEGER, CONSTRAINT INTEG_765432 CHECK (C >= 0))"
        })
        using (var ddl = new FbCommand(sentencia, conexion, tx)) ddl.ExecuteNonQuery();
        using (var regla = new FbCommand("INSERT INTO DB_REGLAS_EXCLUSION (PATRON_NOMBRE, TIPO_COINCIDENCIA, ACTIVA) VALUES ('M55A18_EXCLUIDA', 'EXACTO', 1)", conexion, tx)) regla.ExecuteNonQuery();
        string Clasificacion(string nombre, out string? motivo)
        {
            using var cmd = new FbCommand("SELECT CLASIFICACION, MOTIVO FROM SPDB_LISTAR_OBJETOS_CANONICOS WHERE TIPO_OBJETO = 'TABLE' AND NOMBRE_OBJETO = @nombre", conexion, tx);
            cmd.Parameters.AddWithValue("nombre", nombre);
            using var lector = cmd.ExecuteReader(); Assert.True(lector.Read()); motivo = lector.IsDBNull(1) ? null : lector.GetString(1); return lector.GetString(0);
        }
        Assert.Equal("INTERNO", Clasificacion("DB_CONFIGURACIONES", out _));
        Assert.Equal("EXCLUIDO", Clasificacion("M55A18_EXCLUIDA", out _));
        Assert.Equal("SOPORTADO", Clasificacion("M55A18_SOPORTADO", out _));
        Assert.Equal("NO_SOPORTADO", Clasificacion("M55A18_AMBIGUA", out var motivo));
        Assert.Contains("ambiguo", motivo);
        var error = Assert.Throws<FbException>(() => Hash(conexion, tx, "M55A18_AMBIGUA", "TABLE"));
        Assert.Contains("Constraint de origen ambiguo", error.Message);
        tx.Rollback();
    }

    private static string? Hash(FbConnection conexion, FbTransaction? transaccion, string nombre, string tipo = "EXCEPTION")
    {
        var elementos = Elementos(conexion, transaccion, nombre, tipo);
        return elementos.Count == 0 ? null : CanonicalizadorMetadatos.CalcularSha256(elementos);
    }

    private static List<ElementoCanonico> Elementos(FbConnection conexion, FbTransaction? transaccion, string nombre, string tipo)
    {
        using var cmd = new FbCommand("SELECT SECCION, CLAVE, PROPIEDAD, VALOR FROM SPDB_ELEMENTOS_OBJETO(@tipo, @nombre)", conexion, transaccion);
        cmd.Parameters.AddWithValue("tipo", tipo);
        cmd.Parameters.AddWithValue("nombre", nombre);
        using var lector = cmd.ExecuteReader();
        var elementos = new List<ElementoCanonico>();
        while (lector.Read())
        {
            var nulo = lector.IsDBNull(3);
            elementos.Add(new ElementoCanonico(lector.GetString(0), lector.GetString(1), lector.GetString(2),
                nulo ? null : lector.GetString(3), nulo ? EstadoValorCanonico.Nulo : EstadoValorCanonico.Presente));
        }
        return elementos;
    }

    private static void Ejecutar(FbConnection conexion, FbTransaction tx, string sql)
    {
        using var cmd = new FbCommand(sql, conexion, tx);
        cmd.ExecuteNonQuery();
    }

    private static int NumeroExcepciones(FbConnection conexion, string nombre, FbTransaction? tx = null)
    {
        using var cmd = new FbCommand("SELECT COUNT(*) FROM RDB$EXCEPTIONS WHERE RDB$EXCEPTION_NAME = @nombre", conexion, tx);
        cmd.Parameters.AddWithValue("nombre", nombre);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static int IdExcepcion(FbConnection conexion, string nombre)
    {
        using var cmd = new FbCommand("SELECT RDB$EXCEPTION_NUMBER FROM RDB$EXCEPTIONS WHERE RDB$EXCEPTION_NAME = @nombre", conexion);
        cmd.Parameters.AddWithValue("nombre", nombre);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }

    private static int IdSecuencia(FbConnection conexion, string nombre)
    {
        using var cmd = new FbCommand("SELECT RDB$GENERATOR_ID FROM RDB$GENERATORS WHERE RDB$GENERATOR_NAME = @nombre", conexion);
        cmd.Parameters.AddWithValue("nombre", nombre);
        return Convert.ToInt32(cmd.ExecuteScalar());
    }
}
