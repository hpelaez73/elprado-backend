# Tareas

## 1. Dependencias y configuración

- [ ] 1.1 Agregar `FirebirdSql.Data.FirebirdClient` 10.3.4 y `Dapper` 2.1.72 a `ElPrado.Migraciones.Api` y `ElPrado.Migraciones.Agent`, sin referencias a `ElPrado.Data`, `ElPrado.DataFactory` ni al ERP; verificar `dotnet restore` de ambos proyectos en .NET 7.
- [ ] 1.2 Implementar y registrar las opciones Firebird validadas en `AddMigrationApiServices()` y `AddMigrationAgentServices()` con los timeouts 15/30/300, cadenas requeridas y sin abrir Firebird al inicio; verificar pruebas de valores ausentes, inválidos y válidos, además de la creación de host sin servidor Firebird.
- [ ] 1.3 Documentar la provisión externa de `ConnectionStrings__MigrationRepository` y `ConnectionStrings__LocalDatabase`, incluidos los timeouts y la prohibición de versionar credenciales o duplicar la identidad del Agent; verificar que no se agregan secretos a `appsettings*.json` ni a la documentación.

## 2. Factorías y errores de Firebird

- [ ] 2.1 Crear `Infrastructure/Firebird/IRepositoryConnectionFactory` y `RepositoryConnectionFactory` en API para construir, abrir asíncronamente y liberar `FbConnection` ordinarias; verificar con pruebas de construcción de cadena, pooling habilitado, cancelación y liberación al fallar la apertura.
- [ ] 2.2 Crear `Infrastructure/Firebird/ILocalConnectionFactory` y `LocalConnectionFactory` en Agent para conexiones ordinarias y sesiones dedicadas sin pooling derivadas de `LocalDatabase`; verificar que ambas usan la misma configuración, que la dedicada no ejecuta DDL ni contextos de sesión y que las conexiones no son singletons.
- [ ] 2.3 Implementar una clasificación interna extensible de excepciones Firebird con `DatabaseUnavailable`, `DatabaseAuthenticationFailed`, `DatabaseTimeout`, `DatabaseLockConflict`, `DatabaseConstraintViolation`, `DatabaseSchemaMismatch` y `DatabaseUnknown`; verificar las categorías conocidas, fallback desconocido y que los logs no contienen cadenas ni credenciales.
- [ ] 2.4 Establecer utilidades o convenciones locales para `CommandDefinition` asíncrono con cancelación, timeout, parámetros, alias y transacción explícita; verificar pruebas que confirmen propagación del token, timeout ordinario y ausencia de configuración estática global de Dapper.

## 3. Conectividad y disponibilidad

- [ ] 3.1 Implementar la sonda de API que ejecute `SELECT 1 FROM RDB$DATABASE` a través de la factoría del repositorio y registre un `IHealthCheck` distinguible; verificar éxito, indisponibilidad y timeout con dobles de prueba sin Firebird activo.
- [ ] 3.2 Integrar la sonda Firebird en `GET /health` conservando ruta, anonimato, HTTP 200 cuando proceso y repositorio están saludables y HTTP 503 cuando el repositorio no está disponible; actualizar `HealthEndpointTests` y ejecutar `dotnet test tests/ElPrado.Migraciones.Api.Tests/ElPrado.Migraciones.Api.Tests.csproj`.
- [ ] 3.3 Incorporar la comprobación local equivalente en Agent como capacidad invocable y diagnosticable, sin crear un `BackgroundService`, contrato SignalR ni modificar `IAgentHubConnectionService`; verificar que una falla Firebird no impide inicio, autenticación, conexión o reconexión SignalR mediante `dotnet test tests/ElPrado.Migraciones.Agent.Tests/ElPrado.Migraciones.Agent.Tests.csproj`.

## 4. Verificación de integración

- [ ] 4.1 Agregar pruebas de integración opcionales con una cadena Firebird efímera externa para validar apertura y `SELECT 1 FROM RDB$DATABASE`, manteniéndolas omitibles cuando no haya base configurada; verificar que no requieren ni persisten secretos.
- [ ] 4.2 Ejecutar `openspec validate migraciones-acceso-datos-firebird --strict`, `dotnet build ElPradoWeb.sln` y ambos proyectos de pruebas en alcance; documentar únicamente fallos preexistentes o ajenos al change.
- [ ] 4.3 Verificar manualmente una API con repositorio accesible e inaccesible y un Agent con base local inaccesible; confirmar que `/health` cambia según Firebird, mientras el Agent conserva SignalR y ningún log expone cadenas o credenciales.

## Seguimiento del flujo

- Archivar el change sólo después de implementar, revisar y completar las verificaciones del proyecto.
