# Propuesta

## Motivo

API y Agent ya disponen de ejecución, autenticación y comunicación SignalR, pero aún no pueden acceder de forma controlada a sus respectivas bases Firebird. Esta etapa incorpora el límite mínimo de acceso y diagnóstico necesario antes de construir el motor funcional de migraciones, sin acoplar instalaciones ni transportar credenciales.

## Cambios

- Incorporar acceso Firebird asíncrono y de ciclo de vida acotado en API y Agent, con una factoría propia en cada proceso y sin dependencias al acceso a datos del ERP.
- Agregar configuración Firebird tipada y validada, con timeouts para conexión, comandos ordinarios y, sólo en Agent, futuros comandos de migración; documentar las variables de entorno para las cadenas de conexión.
- Incorporar las modalidades de conexión ordinaria con pooling y sesión dedicada de migración sin pooling en Agent, derivadas de la misma cadena local.
- Mantener `GET /health` para liveness sin dependencias externas y agregar `GET /health/ready` para comprobar el repositorio mediante `SELECT 1 FROM RDB$DATABASE`; conservar el diagnóstico local del Agent independiente de SignalR.
- Definir convenciones y una clasificación extensible para errores de acceso a datos, transacciones explícitas y uso seguro/asíncrono de Dapper.
- Añadir las pruebas unitarias y de integración necesarias sin requerir una instancia Firebird activa para las pruebas existentes.

## Capacidades

### Nuevas capacidades

- `migraciones-acceso-datos-firebird`: Acceso aislado, configurable y diagnosticable de API y Agent a sus bases Firebird respectivas.

### Capacidades modificadas

- `migraciones-base-runtime`: La API conserva la liveness en `/health` y agrega readiness del repositorio en `/health/ready`, ambos anónimos.

## Impacto

Se modificarán únicamente `ElPrado.Migraciones.Api`, `ElPrado.Migraciones.Agent` y sus proyectos de pruebas; `ElPrado.Migraciones.Contracts` seguirá libre de Firebird y Dapper. Se agregarán `FirebirdSql.Data.FirebirdClient` 10.3.4 y Dapper 2.1.72 a API y Agent, versiones ya utilizadas por proyectos .NET 7 del repositorio. No se crean tablas, scripts del motor, endpoints funcionales de migraciones, credenciales versionadas ni canales de comunicación adicionales.
