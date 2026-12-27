# Inventario de extracción de metadatos

## Alcance y fuentes revisadas

La fuente de referencia es `SPDB_CREAR_HASH_OBJETO` del repositorio
`FirebirdMigraciones` y el punto de partida local es el borrador comentado de
`SPDB_ELEMENTOS_OBJETO` junto a `SPDB_LISTAR_OBJETOS_CANONICOS` en
`procedures.sql`. Ninguno se reutiliza para calcular el hash: el primero usa
`HASH()` de Firebird y el segundo todavía no se instala.

| Tipo | Catálogos primarios | Información estructural requerida |
|---|---|---|
| `EXCEPTION` | `RDB$EXCEPTIONS` | mensaje |
| `SEQUENCE` | `RDB$GENERATORS` | valor inicial e incremento; nunca valor corriente |
| `DOMAIN` | `RDB$FIELDS`, `RDB$CHARACTER_SETS`, `RDB$COLLATIONS` | tipo, subtipo, longitud, precisión, escala, nulabilidad, default, validación, charset y collation |
| `TRIGGER` | `RDB$TRIGGERS` | fuente, tipo/evento, relación, estado y secuencia |
| `INDEX` | `RDB$INDICES`, `RDB$INDEX_SEGMENTS`, `RDB$RELATION_CONSTRAINTS` | relación, unicidad, orden, expresión y segmentos ordenados |
| `VIEW` | `RDB$RELATIONS`, `RDB$RELATION_FIELDS`, `RDB$FIELDS` | fuente y columnas en posición estructural |
| `PROCEDURE` | `RDB$PROCEDURES`, `RDB$PROCEDURE_PARAMETERS`, `RDB$FIELDS` | fuente y parámetros entrada/salida ordenados, con tipo o dominio |
| `TABLE` | `RDB$RELATIONS`, `RDB$RELATION_FIELDS`, `RDB$FIELDS` | columnas y atributos, incluidos default, nulabilidad, charset, collation y cálculo |
| constraints de tabla | `RDB$RELATION_CONSTRAINTS`, `RDB$REF_CONSTRAINTS`, `RDB$INDEX_SEGMENTS`, `RDB$CHECK_CONSTRAINTS`, `RDB$TRIGGERS` | PK, FK, UNIQUE y CHECK, orden, destino, reglas y expresión |

## Diferencias y limitaciones detectadas

`SPDB_CREAR_HASH_OBJETO` no satisface el contrato de este change:

- `HASH()` no es SHA-256 y no ofrece una representación UTF-8 versionada de
  cuatro componentes. Además, la concatenación con `|` permite colisiones entre
  valores que contienen el delimitador y convierte varios `NULL` en vacío.
- Su salida depende de una agregación `LIST` en algunos tipos y no expone los
  elementos necesarios para inspección, diagnóstico o pruebas independientes.
- Para tablas toma un subconjunto de columnas y PK/FK/UNIQUE: omite posición,
  tipo completo, dominio explícito frente a implícito, charset/collation,
  columnas calculadas, `CHECK`, reglas de FK y otras propiedades requeridas.
- Para dominios omite subtipo, longitud en caracteres, charset y collation; no
  diferencia dominio explícito de campo generado.
- Para índices omite la fuente de expresión, puede confundir el nombre de una
  constraint con el índice que la implementa y no distingue nombres generados
  de nombres explícitos. Las estadísticas no deben formar parte de la salida.
- Para triggers omite posición; para vistas omite las columnas; para
  procedimientos omite parámetros y atributos de tipo. No ofrece diagnóstico
  para tipo no soportado ni una representación inequívoca de ausencia.
- Aunque normaliza CRLF/CR a LF para algunos textos, no define ni prueba una
  política única para todos los textos, BLOB largos, charset ISO8859_1 y
  literales reservados.

El borrador local ya separa filas en `SECCION`, `CLAVE`, `PROPIEDAD` y `VALOR`,
pero permanece comentado y es incompleto. En particular no cubre constraints,
atributos completos de tipos, charset/collation, columnas calculadas ni el
origen explícito o implícito de dominios; también enumera directamente índices
de constraints, dominios implícitos y secuencias identity. Esas entidades deben
pertenecer a su objeto propietario y no aparecer como objetos de negocio
independientes.

El enumerador actual filtra sólo `RDB$SYSTEM_FLAG = 0`. Esto no permite por sí
solo identificar objetos propios del motor, nombres generados por Firebird o
componentes implícitos. La versión final deberá aplicar reglas explícitas y
diagnosticables, sin excluir por prefijos de negocio genéricos.

## Decisiones pendientes de comprobación en Firebird 3.0.10

Antes de congelar la extracción se comprobará, en fixtures independientes, qué
campos de catálogo permiten distinguir de forma fiable los nombres generados de
constraints/índices y los dominios/identidades implícitos. Si un caso no puede
identificarse sin ambigüedad, se informará como no soportado en vez de certificar
equivalencia. La lista anterior es el inventario de fuentes a verificar contra
Firebird 3.0, SQL Dialect 3 e ISO8859_1.

### Comprobaciones iniciales del enumerador

En las fixtures documentadas en `../tests/fixtures/README.md`, Firebird
3.0.10 informa `RDB$SYSTEM_FLAG = 0` tanto para dominios implícitos como
para índices que implementan restricciones. Por tanto, ese flag no permite
distinguirlos de objetos independientes. Los índices de restricciones se
relacionan mediante `RDB$RELATION_CONSTRAINTS.RDB$INDEX_NAME`.

En una transacción revertida de la segunda fixture se creó una tabla temporal
con una columna identity, una clave primaria y una restricción UNIQUE sin
nombres explícitos. `RDB$RELATION_FIELDS.RDB$GENERATOR_NAME` identificó el
generador de la identity; `RDB$FIELD_SOURCE` apuntó a dominios `RDB$...` y
`RDB$RELATION_CONSTRAINTS` vinculó las restricciones `INTEG_...` con sus
índices generados. Se ejecutó `ROLLBACK` al finalizar. Estos resultados
orientan la implementación, pero aún no demuestran cómo distinguir sin
ambigüedad nombres de restricciones elegidos por usuarios de los generados.

### Contrato del inventario

`SPDB_LISTAR_OBJETOS_CANONICOS` devuelve tipo y nombre junto con
`CLASIFICACION` y `MOTIVO`. `SOPORTADO` identifica objetos candidatos a
extracción; `INTERNO` identifica objetos del motor por una lista explícita;
`EXCLUIDO` informa reglas locales activas o descartes; y `NO_SOPORTADO`
identifica una función, paquete, filtro, collation o tipo de relación aún no
soportado. El consumidor debe revisar el inventario completo y rechazar la
certificación si existe alguna fila `NO_SOPORTADO`; filtrar esas filas y
declarar éxito no es válido. La clasificación no afirma que ya exista un
extractor terminado para cada tipo candidato.

Los campos `RDB$...` implícitos, índices vinculados por
`RDB$RELATION_CONSTRAINTS` y generadores vinculados a identity se representan
en su propietario, no como objetos independientes. La exclusión de campos
generados presupone la política de nombres de negocio sin comillas y sin
signos `$`. Las reglas locales usan la coincidencia exacta o por prefijo de
`DB_REGLAS_EXCLUSION`; `DB_OBJETOS_DESCARTADOS` se informa separadamente como
descarte local. No se excluyen prefijos genéricos del negocio.

La lista de objetos internos está en `SPDB_ES_OBJETO_INTERNO`, que recibe tipo y
nombre. La usan este inventario y el trigger `DDL_AUDITAR_DB`: lo que el inventario
clasifica `INTERNO` es exactamente lo que la auditoría omite por ser del motor. Un
objeto de negocio con prefijo `DB_`, `SPDB_`, `EX_` o `DDL_`, o con el nombre de uno
interno pero de otro tipo, se clasifica y se audita como negocio.

En Firebird 3.0.10 se instalaron los procedimientos sobre las tres fixtures.
`tests/inventario-canonico.sql` pasó en las tres, verificando una identity,
índices de restricciones, un nombre de negocio `DB_`, una exclusión local,
una función no soportada y un objeto interno. Cada ejecución revierte su DDL.
Los tres inventarios completos posteriores coincidieron: 56 filas cada uno.

### Excepciones

La definición usa `RDB$EXCEPTIONS.RDB$EXCEPTION_NAME` y `RDB$MESSAGE`;
`RDB$EXCEPTION_NUMBER` es interno y no se serializa. El extractor emite
`OBJETO/''/TIPO`, `OBJETO/''/NOMBRE` y `OBJETO/''/MENSAJE`. Una excepción
ausente no produce filas; un tipo que aún no tiene extractor produce
`EX_MIG_TIPO_NO_SOPORTADO`, en lugar de un hash de metadatos incompletos.

En Firebird 3.0.10, la prueba de integración de .NET creó en las tres
fixtures una excepción con un mensaje de 319 caracteres, con 300 `á`, y
comprobó los bytes canonicalizados, igualdad, cambio, rollback y DROP. El
SHA-256 CM1 fue
`e06c4e69659e04a748c0d881b17d25312c7f6ad05ff25e1d552280b5cfa27453`,
con IDs internos 8, 10 y 8 respectivamente. La prueba requiere
`MIG_TEST_FIXTURE_DIR`, `FB_USER` y `FB_PASSWORD`; sólo debe ejecutarse
sobre las tres bases descartables y sin credenciales en archivos o argumentos.

### Secuencias

`RDB$GENERATORS` aporta nombre, `RDB$INITIAL_VALUE` y
`RDB$GENERATOR_INCREMENT`. Se excluyen `RDB$GENERATOR_ID` y el valor corriente.
El extractor emite `TIPO`, `NOMBRE`, `INICIAL` e `INCREMENTO` bajo `OBJETO`.

En las tres fixtures Firebird 3.0.10, una secuencia `START WITH 12 INCREMENT
BY 3` produjo el hash CM1
`a868fec6573b72e52ad3bad52e90a40a3356823adfdc5a82c523979f62749d66`
con IDs 27, 29 y 26. `GEN_ID(..., 42)` no modificó el hash; cambiar el
incremento sí lo modificó, rollback lo restauró y DROP devolvió ausencia.
La prueba también compara los cuatro elementos esperados con el SHA-256 real.

### Dominios

Se extraen de `RDB$FIELDS` tipo y subtipo, longitudes en bytes y caracteres,
precisión, escala, nulabilidad, default, validación, longitud de segmento y
cantidad de dimensiones; `RDB$CHARACTER_SETS` y `RDB$COLLATIONS` aportan
sus nombres, y `RDB$FIELD_DIMENSIONS` los límites de cada dimensión ordenada.
Las referencias físicas de catálogo no integran la representación.

En Firebird 3.0.10 se verificó igualdad entre las tres fixtures con el hash
CM1 `dd4f03f1a84feadb6c5e2307bd1e3a8df1488985a969c61994fba55510ca3ed4`.
Las pruebas cubrieron cambio y rollback de default, validación, nulabilidad y
longitud; cambios de charset, collation, precisión, escala y límites de array;
el default incluyó `á`. Tras DROP el hash fue NULL. Los campos físicos
generados no intervienen en el dominio explícito probado.

### Triggers

`RDB$TRIGGERS` aporta fuente BLOB, tipo de evento, relación, estado y
posición. La fuente se conserva completa y CM1 sólo normaliza los finales de
línea. La ausencia se indica con cero filas.

En las tres fixtures se obtuvo el hash CM1
`15a7ec7b6360b5cded3005bb11a58e093725e1de57c25ccfd9340469ed4cf9ad`
para una fuente de más de 35.000 caracteres con `á`, aunque una base recibió
CRLF y las otras LF. Cambiar estado, posición, evento o fuente modificó el
hash y rollback lo restauró. Al recrear el trigger sobre otra relación con la
misma fuente también cambió el hash. DROP produjo ausencia. Las tablas
propietarias de las fixtures independientes tienen IDs físicos distintos.

### Índices

Los índices independientes tienen nombres explícitos. Los que implementan
constraints se incluyen en el propietario y no se listan por separado. De
`RDB$INDICES` se extraen relación, unicidad, dirección, estado y expresión;
`RDB$INDEX_SEGMENTS` aporta columnas y posiciones. No se usa
`RDB$STATISTICS` ni el identificador físico del índice.

En las tres fixtures, el índice compuesto produjo el hash
`6e41aad981d5c3eed1ec3779481b1ed8104166d32a16b696c6f5149c6a69e0a4`
con IDs 3, 4 y 3. Se verificaron orden de segmentos, unicidad, dirección,
estado y rollback, DROP, índice por expresión y cambio de expresión; el hash
de `UPPER(NOMBRE)` fue
`ba08f324bdd876d213d250d71e3ed17a0811be872eeaabf2d60e466c5734af1c`.
`SET STATISTICS` no modificó el hash.

### Vistas

Se extraen `RDB$VIEW_SOURCE` y las columnas de `RDB$RELATION_FIELDS` con
posición, tipo, subtipo, longitud, precisión, escala, nulabilidad, charset y
collation. Un dominio explícito conserva su nombre; un campo generado
`RDB$...` se representa por sus atributos sin incluir su nombre físico.

Las tres fixtures produjeron el hash CM1
`8b38421fe71b0ae38bea0f9da020287f07cea492ea0cad0443d941406e737a19`
para una vista con fuente de más de 35.000 caracteres, una columna ISO8859_1
y variantes CRLF/LF. Sus campos generados fueron `RDB$99`, `RDB$102` y
`RDB$95`. Se verificó modificación de orden y fuente, rollback y DROP.

### Procedimientos y parámetros

`RDB$PROCEDURES` aporta fuente y tipo de procedimiento;
`RDB$PROCEDURE_PARAMETERS` aporta dirección, posición, nombre, default,
nulabilidad, mecanismo y referencias `TYPE OF COLUMN`. Se incorporan los
atributos de `RDB$FIELDS`, charset, collation y dimensiones. Los dominios
explícitos conservan nombre y los campos `RDB$...` se representan por tipo,
sin su nombre generado. Los procedimientos y triggers externos con motor
externo se clasifican como no soportados.

La comparación de las tres fixtures con una fuente de más de 35.000
caracteres y variantes CRLF/LF produjo el hash CM1
`90ddee0a8ee9839bdc61e85281a0604a205c8e89abed0fb29034d75a9062b0da`;
los campos implícitos fueron `RDB$318`, `RDB$264` y `RDB$229`. Se
verificaron entradas y salidas, dominio explícito, tipos, escala, charset,
cambio de firma y fuente, rollback y DROP.

### Tablas y origen de nombres de constraints

Las columnas se obtienen de `RDB$RELATION_FIELDS` y `RDB$FIELDS`; los
dominios explícitos conservan su nombre y los implícitos `RDB$...` se
representan por sus atributos. `RDB$RELATION_CONSTRAINTS` vincula las
restricciones con sus índices; `RDB$INDEX_SEGMENTS` aporta las columnas
ordenadas, `RDB$REF_CONSTRAINTS` el destino y reglas de FK, y
`RDB$CHECK_CONSTRAINTS` / `RDB$TRIGGERS` la fuente de CHECK. Los IDs y
nombres internos de índices y triggers generados no deben entrar al hash.

Se comprobó una ambigüedad real en Firebird 3.0.10 con dos bases nuevas.
En la primera se ejecutó `CREATE TABLE Z_AMBIGUA (ID INTEGER, CHECK (ID > 0))`;
en la segunda, tras crear y eliminar una tabla temporal, se ejecutó
`CREATE TABLE Z_AMBIGUA (ID INTEGER, CONSTRAINT INTEG_1 CHECK (ID > 0))`.
Los IDs de tabla fueron 128 y 129 y los campos implícitos `RDB$1` y `RDB$2`,
pero ambos catálogos informaron la constraint `INTEG_1`, tipo CHECK, índice
NULL, triggers `CHECK_1` y `CHECK_2`, `SYSTEM_FLAG = 3` y la misma fuente
`CHECK (ID > 0)`. En el primer DDL el nombre fue generado; en el segundo se
escribió explícitamente. Esos datos no permiten distinguir ambos casos.

Por ello, una constraint cuyo nombre tenga el patrón reservado generado
`INTEG_` seguido exclusivamente por dígitos deberá provocar un diagnóstico
de incompatibilidad: no se puede eliminar su nombre suponiendo que fue
generado ni conservarlo suponiendo que fue explícito. Esto implementa la
regla de fallo explícito del diseño; los nombres no ambiguos se conservan.
Las constraints internas `NOT NULL` se representan como nulabilidad de columna,
no como constraints independientes. Las bases usadas para la comprobación
son `nombres-e.fdb` y `nombres-f.fdb` en el directorio descartable de fixtures.

La extracción de columnas incorpora tipo completo, dominio, orden, defaults
de columna y dominio, nulabilidad, validación, charset/collation, expresión
calculada, dimensiones e identidad sin su generador físico. La prueba de
columnas activó temporalmente la rama TABLE sólo en las fixtures; el script
entregado mantiene TABLE bloqueado hasta que se complete la extracción de
constraints, para no certificar hashes parciales.

En Firebird 3.0.10, las tres fixtures produjeron el hash de columnas
`ce28852401b7adc70250cabf1be62e232737229ba85157ad893cb9592262c73d`,
con campos implícitos `RDB$149`, `RDB$160` y `RDB$141`. Se verificaron
dominios explícitos, identidad, defaults (incluidos NULL y vacío),
nulabilidad, longitud, precisión, escala, posición, calculada, charset,
collation, rollback y DROP.

La rama TABLE ya incluye además PK, FK, UNIQUE y CHECK. Se preservan nombres
no ambiguos, índices de nombre explícito, columnas y posiciones, destino de
FK, reglas de actualización y borrado y fuente CHECK. Ante `INTEG_<dígitos>`
en una constraint propia o referenciada, el inventario informa
`NO_SOPORTADO` y el extractor lanza `EX_MIG_CONSTRAINT_AMBIGUA` antes de
emitir elementos. Esto incluye el caso en que un usuario elija explícitamente
ese nombre; el catálogo no permite distinguirlo del generado.

Una tabla con PK, UNIQUE, CHECK y FK simples y compuestas produjo en las
tres fixtures el hash
`9e7e0c691affb113cb001bce6d9e5fb9a4e8a28db1d2a2a094e0bf4c7beebf6a`.
Se probaron eliminación y rollback de cada constraint, las dos reglas de FK,
expresión CHECK, destino y orden de segmentos, DROP y rechazo de nombres
automáticos y explícitos ambiguos. El conjunto de nueve pruebas reales de
extracción pasó en Firebird 3.0.10.

## Herramienta auxiliar elegida

Se amplía `tools/ElPrado.Migraciones.HashTool`, sin crear proyecto nuevo. Su
invocación sin argumentos seguirá solicitando la credencial y produciendo el
hash PBKDF2 actual; por lo tanto no altera el flujo documentado en
`docs/migraciones/autenticacion.md` ni el uso de `Pbkdf2PasswordHasher`.

Se agregará un modo explícito de pruebas estructurales, separado del modo de
credenciales, para serializar elementos recibidos en archivos de fixture y
calcular SHA-256. No requerirá contraseña, no la leerá ni reutilizará código de
autenticación. La herramienta es apropiada porque ya es ejecutable net7.0
aislado, evita introducir servicios funcionales del Agent y puede incorporar el
proveedor Firebird que ya usan API y Agent (versión 10.3.4) cuando corresponda
consultar fixtures reales. No se necesita ni se solicita aprobación para crear
otro proyecto, porque no se creará uno.
