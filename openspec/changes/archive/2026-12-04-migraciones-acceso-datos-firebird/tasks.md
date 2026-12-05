# Tareas

## 1. Dependencias y configuración

- [x] 1.1 Agregar `FirebirdSql.Data.FirebirdClient` 10.3.4 y `Dapper` 2.1.72 a `ElPrado.Migraciones.Api` y `ElPrado.Migraciones.Agent`, sin referencias a `ElPrado.Data`, `ElPrado.DataFactory` ni al ERP; verificar `dotnet restore` de ambos proyectos en .NET 7.
- [x] 1.2 Implementar y registrar las opciones Firebird validadas en `AddMigrationApiServices()` y `AddMigrationAgentServices()` con los timeouts 15/30/300, cadenas requeridas y sin abrir Firebird al inicio; verificar pruebas de valores ausentes, inválidos y válidos, además de la creación de host sin servidor Firebird.
- [x] 1.3 Documentar la provisión externa de `ConnectionStrings__MigrationRepository` y `ConnectionStrings__LocalDatabase`, incluidos los timeouts y la prohibición de versionar credenciales o duplicar la identidad del Agent; verificar que no se agregan secretos a `appsettings*.json` ni a la documentación.

## 2. Factorías y errores de Firebird

- [x] 2.1 Crear `Infrastructure/Firebird/IRepositoryConnectionFactory` y `RepositoryConnectionFactory` en API para construir, abrir asíncronamente y liberar `FbConnection` ordinarias; verificar con pruebas de construcción de cadena, pooling habilitado, cancelación y liberación al fallar la apertura.
- [x] 2.2 Crear `Infrastructure/Firebird/ILocalConnectionFactory` y `LocalConnectionFactory` en Agent para conexiones ordinarias y sesiones dedicadas sin pooling derivadas de `LocalDatabase`; verificar que ambas usan la misma configuración, que la dedicada no ejecuta DDL ni contextos de sesión y que las conexiones no son singletons.
- [x] 2.3 Implementar una clasificación interna pequeña y extensible con `DatabaseUnavailable`, `DatabaseAuthenticationFailed`, `DatabaseTimeout`, `DatabaseLockConflict`, `DatabaseConstraintViolation`, `DatabaseSchemaMismatch` y `DatabaseUnknown`, evitando duplicación innecesaria entre procesos; verificar categorías, fallback y logs seguros incluso con excepciones del proveedor que contienen secretos.
- [x] 2.4 Establecer utilidades o convenciones locales para `CommandDefinition` asíncrono con cancelación, timeout, parámetros, alias y transacción explícita; verificar pruebas que confirmen propagación del token, timeout ordinario y ausencia de configuración estática global de Dapper.

## 3. Conectividad y disponibilidad

- [x] 3.1 Implementar la sonda de API que ejecute `SELECT 1 FROM RDB$DATABASE` a través de la factoría del repositorio y registre un `IHealthCheck` distinguible; verificar éxito, indisponibilidad y timeout con dobles de prueba sin Firebird activo.
- [x] 3.2 Seleccionar con tags o predicados estándar la liveness sin dependencias externas en `GET /health` y la sonda Firebird en `GET /health/ready`, ambos anónimos; verificar 200 en liveness con Firebird inaccesible y 200/503 en readiness según disponibilidad, y ejecutar `dotnet test tests/ElPrado.Migraciones.Api.Tests/ElPrado.Migraciones.Api.Tests.csproj` sin base externa.
- [x] 3.3 Incorporar la comprobación local equivalente en Agent como capacidad invocable y diagnosticable, sin crear un `BackgroundService`, contrato SignalR ni modificar `IAgentHubConnectionService`; verificar que una falla Firebird no impide inicio, autenticación, conexión o reconexión SignalR mediante `dotnet test tests/ElPrado.Migraciones.Agent.Tests/ElPrado.Migraciones.Agent.Tests.csproj`.

## 4. Verificación de integración

- [x] 4.1 Agregar pruebas de integración opcionales con una cadena Firebird efímera externa para validar apertura y `SELECT 1 FROM RDB$DATABASE`, manteniéndolas omitibles cuando no haya base configurada; verificar que no requieren ni persisten secretos.
- [x] 4.2 Ejecutar `openspec validate migraciones-acceso-datos-firebird --strict`, `dotnet build ElPradoWeb.sln` y ambos proyectos de pruebas en alcance; documentar únicamente fallos preexistentes o ajenos al change.
  - Resultado (2026-12-04): validación estricta correcta; compilación correcta (0 errores, 134 advertencias existentes de compatibilidad net7.0 y nulabilidad); Agent 19/19 correcto. API 50/51: falla ajena `AgentSignalRIntegrationTests.Real_https_hub_supports_authenticated_presence_ping_and_disconnect` por vencimiento de su plazo interno de reconexión de 30 s en la línea 132. El change sólo agrega la configuración de repositorio requerida por las nuevas opciones a esa prueba, sin modificar el flujo SignalR.
- [x] 4.3 Verificar manualmente el inicio de API sin Firebird, ambos endpoints con repositorio accesible e inaccesible y un Agent con base local inaccesible; confirmar liveness 200, readiness 200/503 según Firebird, SignalR operativo y logs sin secretos.
  - Cierre autorizado por el usuario con la evidencia automatizada disponible. No se realizó la verificación manual ni se confirmó readiness 200 contra un Firebird accesible; la prueba completa de reconexión SignalR falló por timeout, según 4.2. Estas limitaciones permanecen pendientes de comprobación en un entorno configurado.

## Seguimiento del flujo

- Archivar el change sólo después de implementar, revisar y completar las verificaciones del proyecto.
