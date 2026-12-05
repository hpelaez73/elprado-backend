# Propuesta

## Motivo

La API y los Agent ya poseen conectividad Firebird aislada, pero el repositorio central aún no tiene un motor SQL propio para conservar el catálogo de migraciones, sus hashes y su trazabilidad. Se requiere adaptar el comportamiento probado de FirebirdMigraciones sin trasladar sus dependencias de JK3, staging, usuarios ni prerrequisitos a ElPrado.

## Cambios

- Definir el esquema instalable del repositorio central de migraciones bajo `database/migraciones/repository/`, autónomo de JK3 y apto para una base Firebird nueva.
- Conservar y adaptar el catálogo de scripts, sentencias ordenadas, hashes oficiales, resoluciones de conflictos, entornos, historial por entorno, cambios pendientes, catálogo versionado del motor cliente y reglas de exclusión.
- **BREAKING**: eliminar del diseño heredado las tablas `DB_SEMI_*`, usuarios/roles, clasificación JK3, prerrequisitos y todos los procedimientos, dominios y llamadas dependientes de JK3.
- Delegar en futuros casos de uso .NET la preparación, selección, validación, publicación y orquestación; mantener en Firebird sólo persistencia, integridad y consultas/metadatos justificadamente transaccionales.
- Incorporar una representación durable de la publicación central confirmada que permita reconciliar posteriormente su registro en el entorno de origen, sin usar staging.
- Documentar los contratos de datos que el futuro motor cliente deberá respetar, sin implementar ese motor, endpoints, SignalR ni código C#.

## Capacidades

### New Capabilities

- `migraciones-motor-sql-repositorio`: Repositorio Firebird central instalable y autónomo que preserva catálogo, integridad, auditoría y contratos durables de las migraciones distribuidas.

### Modified Capabilities

- Ninguna.

## Impacto

El cambio planifica nuevos scripts SQL y documentación bajo `database/migraciones/`; no modifica todavía código, contratos públicos, endpoints, SignalR, proyectos .NET ni bases existentes. La futura API usará su conexión exclusiva `MigrationRepository`, y los Agent continuarán aislados de las bases de otras instalaciones. El diseño se basa en FirebirdMigraciones `4e03c9608aeacb5ed8dee339f669fee54e343718` y debe validar su ejecución con Firebird 3/Dialect 3 antes de implementarse.
