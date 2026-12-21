# Visión general de arquitectura

## Estado actual confirmado

La solución `ElPradoWeb.sln` es un backend .NET 7 organizado en proyectos. `ElPrado.WebApi` es la fachada para el frontend; `Afip.WebApi` contiene la integración WSFE/AFIP; `ElPrado.McpApi` expone una fachada MCP y `ElPrado.Workers` ejecuta procesos de fondo.

Las capas principales de El Prado son `ElPrado.Core`, `ElPrado.Dto`, `ElPrado.Data`, `ElPrado.DataFactory`, `ElPrado.Services` y `ElPrado.Reports`. La persistencia usa Firebird a través de Dapper, repositorios y `UnitOfWork`. Las APIs usan ASP.NET Core, JWT, Swagger/OpenAPI y Serilog. Las pruebas están en `ElPrado.Tests` y utilizan xUnit.

```text
Consumidores
  |-- frontend --> ElPrado.WebApi --> Services --> Data / DataFactory --> Firebird
  |-- MCP -------> ElPrado.McpApi  --> Services / Data
  `-- WSFE/AFIP -> Afip.WebApi     --> Afip.Services / Afip.Data ------> Firebird y AFIP

ElPrado.Workers --> Services / Data
```

## Límites y restricciones

- No exponer `Afip.WebApi` directamente al frontend; el frontend consume `ElPrado.WebApi`.
- La separación entre las fachadas API debe preservarse.
- Los cambios de datos deben validar primero el comportamiento real de Firebird, sus stored procedures y sus consumidores.
- La estructura refleja el estado existente. No propone una migración tecnológica ni una modificación de arquitectura.
