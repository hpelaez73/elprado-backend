# Configuración SDD del repositorio

## APROBACION

La implementación requiere aprobación humana explícita de la spec; un PR aprobado puede satisfacerla si el equipo así lo acuerda.

## RESTRICCIONES_PROYECTO

No modificar schema ni stored procedures Firebird sin verificar primero su comportamiento, parámetros y consumidores. Mantener la separación entre las fachadas `ElPrado.WebApi` y `Afip.WebApi`. Las restricciones permanentes están en `AGENTS.md`.

## TESTING_FRAMEWORK

xUnit en `ElPrado.Tests`. Comando comprobado: `dotnet test ElPrado.Tests\ElPrado.Tests.csproj --no-restore` (48 pruebas correctas el 2026-12-21). El comando emite advertencias por dependencias que no declaran compatibilidad con `net7.0`; no se modificaron dependencias durante esta inicialización.

## PLAN_POR_FASES

Para estadísticas de parcelas, consultar `docs/roadmap-estadisticas.md`. No duplicar sus fases en este archivo.

## DOCUMENTACION

Consolidar conocimiento duradero mediante `$sdd-close` en `docs/`, actualizando primero los documentos existentes. Crear ADR solo ante una decisión arquitectónica aprobada y duradera. `openspec/` se conserva como antecedente: no migrar durante la inicialización; una migración futura debe usar `$sdd-migrate-openspec` y registrar aquí sus excepciones si las hubiera.
