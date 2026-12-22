# Propuesta

## Motivo

La gerencia necesita indicadores consistentes de inhumaciones que no dupliquen fallecidos cuando cambian de parcela, son exhumados o vuelven a inhumarse. El modelo de `DET_INHUMADOS` ya define cada fila como un período de permanencia, por lo que permite clasificar el estado de cada fallecido sin inferir el orden de los movimientos a partir de sus fechas.

## Cambios propuestos

- Incorporar estadísticas agregadas desde `DET_INHUMADOS`, agrupadas por fallecido y sin utilizar `INHUMACION` ni `DET_INHUMADOS_LUGARES`.
- Calcular la primera inhumación con la fecha mínima; determinar el estado actual por la existencia de un período abierto (`FECHA_EXHUMACION IS NULL`) y la exhumación definitiva por la ausencia de períodos abiertos.
- Detectar varias filas abiertas para un mismo fallecido como anomalía de datos, sin duplicar su aporte estadístico ni exponer información individual.
- Documentar y probar los períodos abiertos, cerrados, reinhumaciones y fechas iguales, que pueden ocurrir por motivos administrativos y no son ambiguas.

## Capacidades

### Nuevas capacidades

- `estadisticas-inhumaciones`: Define indicadores agregados por fallecido a partir de sus períodos de permanencia y su estado abierto o cerrado.
- `estadisticas-inhumaciones-api`: Expone a consumidores autenticados el resumen y la evolución mensual agregados de inhumaciones.

### Capacidades modificadas

- Ninguna.

## Impacto

- Firebird: dos procedimientos de lectura sobre `DET_INHUMADOS`; se medirán tiempos y planes antes de agregar índices.
- Backend: DTOs, repositorio Dapper, servicio, registro en `IUnitOfWork`/`UnitOfWork`, controlador y pruebas en los proyectos de ElPrado.
- No modifica tablas operativas, estadísticas de parcelas ni los flujos de inhumación o exhumación.
