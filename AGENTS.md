# Guía para agentes

## Contexto

Backend de El Prado: APIs y procesos para clientes, parcelas, obituarios, pagos, comprobantes, reportes y la integración AFIP. La solución `ElPradoWeb.sln` organiza el código por capas y proyectos.

## Stack y comandos comprobados

- .NET 7 / C#, ASP.NET Core Web API, Firebird y Dapper.
- APIs: `ElPrado.WebApi`, `ElPrado.McpApi` y `Afip.WebApi`; proceso en segundo plano: `ElPrado.Workers`.
- Pruebas: xUnit en `ElPrado.Tests`.
- Ejecutar pruebas: `dotnet test ElPrado.Tests\ElPrado.Tests.csproj --no-restore`.
- Ejecutar la API principal en desarrollo: `dotnet run --project .\ElPrado.WebApi\ElPrado.WebApi.csproj --launch-profile http`.

## Restricciones permanentes

- Mantener las capas, contratos públicos y la separación entre `ElPrado.WebApi` y `Afip.WebApi`.
- Para Firebird, verificar esquema, stored procedures, parámetros y semántica antes de modificarlos; usar consultas parametrizadas y no SQL dinámico libre.
- No versionar credenciales ni valores de configuración local. Las operaciones que afecten servicios, datos o despliegues requieren la skill `$agent-safety-conventions`.
- Aplicar `$dotnet-conventions` y `$firebird-conventions` en los cambios correspondientes. Las skills locales de OpenSpec permanecen disponibles en `.agents/skills/` para consultar antecedentes o cuando se solicite expresamente.

## Flujo SDD

Las nuevas funcionalidades siguen el SDD compartido: usar Plan Mode para exploración; `$sdd-roadmap` si hay varias fases; `$sdd-spec` para crear `specs/<numero>-<feature>/spec.md` y `tasks.md`; implementar con `$sdd-work` solo después de la aprobación humana de la spec; y consolidar conocimiento y cerrar el ciclo con `$sdd-close`.

OpenSpec se conserva como historial de cambios existentes en `openspec/`. No crear nuevos changes de OpenSpec salvo solicitud expresa. Una eventual migración se realiza separadamente con `$sdd-migrate-openspec`.

## Referencias

Empezar por [docs/INDEX.md](docs/INDEX.md). `docs/` y `specs/` son las fuentes habituales para documentación y especificaciones vigentes.
