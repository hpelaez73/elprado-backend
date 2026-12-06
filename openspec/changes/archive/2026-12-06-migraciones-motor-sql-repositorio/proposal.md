# Propuesta

## Motivo

Migraciones necesita un repositorio Firebird central, instalable y autónomo, que conserve el catálogo oficial de scripts y su integridad sin heredar dependencias de JK3. El modelo debe dejar una evidencia durable de cada publicación central para que una etapa posterior pueda consolidarla en su origen sin perder trazabilidad.

## Cambios

- Definir el motor SQL central: dominios y tipos compatibles con Firebird 3/Dialect 3, tablas, relaciones, restricciones, índices, excepciones justificadas, datos iniciales y documentación relacional.
- Incorporar `DB_PUBLICACIONES_MIGRACIONES` y `DB_PUBLICACIONES_AUDITORIAS` como registros durables de una publicación central confirmada, con operación idempotente y consolidación local separada.
- Eliminar el workflow JK3 `BORRADOR/APROBADO/RECHAZADO`: un script es oficial al confirmar la transacción central; su aplicación por entorno y la consolidación de origen son dimensiones independientes.
- Proteger mediante restricciones, permisos documentados y triggers la inmutabilidad de la cabecera y las sentencias de un script publicado.
- Definir el contrato de hashes, altas, bajas, conflictos y resoluciones para que una publicación futura revalide todo el estado relevante.
- Definir instalación mediante `isql`, pruebas SQL descartables de instalación e integridad, y documentación del modelo.
- **BREAKING**: excluir staging `DB_SEMI_*`, usuarios y roles SQL, clasificación JK3, prerrequisitos, procedimientos heredados y dependencias transitivas de JK3.

## Capacidades

### New Capabilities

- `migraciones-motor-sql-repositorio`: Repositorio Firebird central autónomo que preserva scripts oficiales, hashes, publicaciones confirmadas e integridad relacional para Migraciones.

### Modified Capabilities

- Ninguna.

## Impacto

El change producirá únicamente artefactos SQL, pruebas SQL y documentación bajo `database/migraciones/` en su etapa de implementación. No modifica ahora código .NET, endpoints, Dapper, SignalR, administración, reconciliación ni ejecución automática de migraciones; esas funcionalidades se mantienen en backlog posterior.
