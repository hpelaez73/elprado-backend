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
`DB_CONFIGURACIONES.ESTADO_BASELINE = 'PENDIENTE'`.

Al finalizar, `DDL_AUDITAR_DB` queda activo. Los DDL de negocio posteriores se
registran en la misma transacción, salvo una regla de exclusión activa, un
objeto descartado o una sesión marcada como migración controlada. La instalación
no modifica los objetos ni los datos de negocio existentes.

No se debe adquirir `DB_BLOQUEO_DEPLOY`, publicar ni desplegar mientras la
baseline siga pendiente. La inicialización, cálculo SHA-256, publicación y
consolidación pertenecen a flujos posteriores. Antes de devolver una conexión
dedicada, el ejecutor debe limpiar ambos contextos mediante
`SPDB_DESACTIVAR_EN_MIGRACION`; véase [sesiones.md](sesiones.md).

## Verificación descartable

Sobre una fixture ISO8859_1 creada con `tests/fixtures/client-baseline.sql` y
`client-data.sql`, ejecutar `install.sql` y luego
`tests/client-suite.sql` con `isql -b -ch UTF8`. La suite usa `SET BAIL ON` y
comprueba preservación de la baseline, ausencia de herencia JK3/staging,
integridad, auditoría DDL e idempotencia local. Las dos conexiones para bloqueo
se ejercitan con `client-bloqueo-adquirir.sql` y
`client-bloqueo-conflicto.sql` sobre la misma base descartable. Tras confirmar
la primera adquisición, `client-rollback-transaccion.sql` comprueba que el
bloqueo persiste frente al rollback de DDL, auditoría e historial;
`client-bloqueo-recuperar.sql` comprueba la recuperación explícita sin TTL.
