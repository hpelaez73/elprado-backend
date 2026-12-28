# Motor SQL de migraciones cliente

Este directorio instala el motor local en una base cliente Firebird 3/Dialect 3.
No instala usuarios, roles, staging, prerrequisitos, rutas, credenciales ni
objetos `DB_SEMI_*`; tampoco ejecuta API, Agent, DDL de negocio ni la
inicialización funcional de la baseline.

## Instalación

Realizarla sólo durante una ventana de mantenimiento, sin otras conexiones que
puedan emitir DDL. Conectarse a la base cliente existente y ejecutar
`install.sql` mediante `isql` con Dialect 3 y `UTF8`. El instalador crea sólo
los metadatos `DB_*` y procedimientos del motor, confirma la instalación y deja
`DB_CONFIGURACIONES.ESTADO_BASELINE = 'PENDIENTE'` y `ENTORNO` sin definir.

Al finalizar, `DDL_AUDITAR_DB` queda activo. Los DDL de negocio posteriores se
registran en la misma transacción, salvo un objeto del inventario interno, una
regla de exclusión activa, un objeto descartado o una sesión marcada como
migración controlada. El inventario interno compara tipo y nombre exactos: un
objeto de negocio se audita aunque se llame `DB_`, `SPDB_`, `EX_` o `DDL_`. La instalación
no modifica los objetos ni los datos de negocio existentes.

### Entorno (obligatorio)

Después de instalar, configurar el entorno de esa base: `DEV`, `PROD_A` o `PROD_B`.

```sql
EXECUTE PROCEDURE SPDB_CONFIGURAR_ENTORNO('PROD_A');
COMMIT;
SELECT ENTORNO, ESTADO_BASELINE FROM DB_CONFIGURACIONES;
```

Se asigna una sola vez: repetir el mismo valor no tiene efecto y otro distinto se
rechaza. Sin entorno la baseline no puede quedar `INICIALIZADA` y, por lo tanto,
no se puede adquirir el bloqueo.

### Fechas

Las fechas del motor son hora local de Argentina. Antes de instalar con datos reales
verifique la zona horaria y el reloj del servidor. El procedimiento, la conversión con
.NET y la lectura de bases anteriores están en [Fechas](../README.md#fechas).

`DB_HASHES_OBJETOS.FECHA_ACTUALIZACION` es la fecha del último cambio de los hashes, de
`EXISTE_ACTUAL` o de `VERSION_CANONICALIZACION`. En un alta la asigna el motor si se
omite. Al modificar la fila, el componente que inicializa la baseline, consolida una
migración o refresca el estado debe informarla con `CURRENT_TIMESTAMP` en la misma
sentencia: el motor no la renueva y acepta la omisión, que deja la fecha anterior. No la
use para decidir si un hash está vigente. Un DDL directo no cambia los hashes ni su
fecha; su momento consta en `DB_AUDITORIA_CAMBIOS.FECHA_AUDITORIA`.

### Usuario técnico del ejecutor

La instalación no crea usuarios ni roles. `grants.sql` concede tablas y excepciones
a los procedimientos de bloqueo, de modo que el operador sólo debe otorgar su
ejecución al usuario existente que corresponda:

```sql
GRANT EXECUTE ON PROCEDURE SPDB_ESTADO_BLOQUEO_DEPLOY TO USER <usuario>;
GRANT EXECUTE ON PROCEDURE SPDB_ADQUIRIR_BLOQUEO_DEPLOY TO USER <usuario>;
GRANT EXECUTE ON PROCEDURE SPDB_RECUPERAR_BLOQUEO_DEPLOY TO USER <usuario>;
GRANT EXECUTE ON PROCEDURE SPDB_LIBERAR_BLOQUEO_DEPLOY TO USER <usuario>;
COMMIT;
```

No conceda las tablas `DB_*` al usuario: podría falsear el bloqueo y su historial.
Los DDL de negocio de un usuario que no es propietario se auditan sin concesiones
adicionales (comprobado en Firebird 3.0.10).

No se debe adquirir `DB_BLOQUEO_DEPLOY`, publicar ni desplegar mientras la
baseline siga pendiente. La inicialización, cálculo SHA-256, publicación y
consolidación pertenecen a flujos posteriores. Antes de devolver una conexión
dedicada, el ejecutor debe limpiar ambos contextos mediante
`SPDB_DESACTIVAR_EN_MIGRACION`; véase [sesiones.md](sesiones.md).

## Verificación descartable

`tests/New-MotorAuxiliar.ps1 -Motor cliente -Nombre <base> -ConBaseline` crea bajo
`database/` una fixture ISO8859_1 con `tests/fixtures/client-baseline.sql` y
`client-data.sql`, e instala el motor. Desde `tests/`, ejecutar luego
`client-suite.sql` con `isql -b -ch UTF8`. La suite usa `SET BAIL ON` y
comprueba preservación de la baseline, ausencia de herencia JK3/staging,
integridad, auditoría DDL e idempotencia local. Las dos conexiones para bloqueo
se ejercitan con `client-bloqueo-adquirir.sql` y
`client-bloqueo-conflicto.sql` sobre la misma base descartable. Tras confirmar
la primera adquisición, `client-rollback-transaccion.sql` comprueba que el
bloqueo persiste frente al rollback de DDL, auditoría e historial;
`client-bloqueo-recuperar.sql` comprueba la recuperación explícita sin TTL.

Antes de esos scripts de bloqueo, y después de `client-suite.sql`, se puede comprobar el
privilegio mínimo con `client-privilegios-preparar.sql`,
`client-privilegios-tecnico.sql` (con `isql -user MIG_PRUEBA_TECNICO` y la ruta
local sin servidor, para no crear un usuario) y `client-privilegios-verificar.sql`.

Al agregar o quitar un objeto del motor se debe actualizar
`SPDB_ES_OBJETO_INTERNO`. Lo comprueba `client-inventario-interno.sql`, que se
ejecuta en una base creada **sin** `-ConBaseline`.
