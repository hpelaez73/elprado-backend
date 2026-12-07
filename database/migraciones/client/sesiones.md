# Sesiones de migración

El ejecutor futuro debe utilizar una conexión dedicada, sin pooling, durante cada operación. Debe establecer `USER_SESSION.OPENSPEC_CHANGE` cuando corresponda y ejecutar `SPDB_ACTIVAR_EN_MIGRACION` antes del DDL controlado. Estos contextos son etiquetas de flujo y no otorgan autorización ni bloquean DDL de otras conexiones.

En un bloque `finally`, incluso si falla o se revierte la transacción, debe ejecutar `SPDB_DESACTIVAR_EN_MIGRACION` en esa misma conexión. El procedimiento elimina tanto `EN_MIGRACION` como `OPENSPEC_CHANGE`. Un rollback, incluso a un savepoint, no sustituye esta limpieza. Si no puede garantizarla, debe descartar la conexión en lugar de reutilizarla.

Verificación en Firebird 3.0.10 con `isql`: tras establecer ambos contextos, la ejecución de `SPDB_DESACTIVAR_EN_MIGRACION` devolvió `NULL` para ambos en la misma conexión.
