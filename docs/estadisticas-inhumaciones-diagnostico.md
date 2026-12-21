# Diagnóstico de empates de estadísticas de inhumaciones

Fecha de ejecución: 2026-11-08.

La siguiente consulta se ejecutó mediante la conexión Firebird de solo lectura
disponible para el proyecto. Agrupa exclusivamente por `COD_INHUMADO` y no usa
`COD_DET_INHUMADO` para inferir un orden cronológico.

```sql
WITH CANONICOS AS (
  SELECT
    COD_INHUMADO,
    MIN(FECHA_INHUMACION) AS PRIMERA_INHUMACION,
    MAX(FECHA_INHUMACION) AS ULTIMA_INHUMACION,
    MAX(FECHA_EXHUMACION) AS ULTIMA_EXHUMACION
  FROM DET_INHUMADOS
  GROUP BY COD_INHUMADO
)
SELECT
  (SELECT COUNT(*) FROM DET_INHUMADOS DI
   WHERE DI.FECHA_INHUMACION IS NULL AND DI.FECHA_EXHUMACION IS NULL) AS FILAS_SIN_FECHAS,
  (SELECT COUNT(*) FROM CANONICOS C
   WHERE C.ULTIMA_INHUMACION IS NOT NULL
     AND C.ULTIMA_EXHUMACION IS NOT NULL
     AND C.ULTIMA_INHUMACION = C.ULTIMA_EXHUMACION) AS EMPATES_EXACTOS,
  (SELECT COUNT(*) FROM CANONICOS C
   WHERE C.PRIMERA_INHUMACION IS NULL) AS SIN_INHUMACION
FROM RDB$DATABASE;
```

Resultado:

| Métrica | Cantidad |
| --- | ---: |
| Filas sin fechas | 0 |
| Fallecidos con empate exacto | 24 |
| Fallecidos sin inhumación válida | 0 |

Los 24 empates permanecen sin clasificación. La conexión no identifica si la
base es una copia representativa; esa condición y una regla de negocio
auditable deben confirmarse antes de incorporarlos a los procedimientos y a
las pruebas.

## Contraste canónico por período

Se completó el contraste con una segunda consulta de solo lectura. Las
clasificaciones se obtienen exclusivamente de `DET_INHUMADOS`, agrupando antes
por `COD_INHUMADO`; no se seleccionaron ni persistieron identificadores ni
datos personales.

```sql
WITH CANONICOS AS (
  SELECT
    COD_INHUMADO,
    COUNT(*) AS PERIODOS,
    SUM(CASE WHEN FECHA_EXHUMACION IS NULL THEN 1 ELSE 0 END) AS ABIERTOS
  FROM DET_INHUMADOS
  GROUP BY COD_INHUMADO
)
SELECT
  SUM(CASE WHEN PERIODOS = 1 AND ABIERTOS = 1 THEN 1 ELSE 0 END) AS UNA_ABIERTA,
  SUM(CASE WHEN PERIODOS = 1 AND ABIERTOS = 0 THEN 1 ELSE 0 END) AS UNA_CERRADA,
  SUM(CASE WHEN PERIODOS > 1 AND ABIERTOS = 0 THEN 1 ELSE 0 END) AS VARIAS_CERRADAS,
  SUM(CASE WHEN PERIODOS > 1 AND ABIERTOS > 0 THEN 1 ELSE 0 END) AS REINHUMADOS_ACTUALES,
  SUM(CASE WHEN ABIERTOS > 1 THEN 1 ELSE 0 END) AS MULTIPLES_ABIERTAS
FROM CANONICOS;
```

| Clasificación | Cantidad |
| --- | ---: |
| Una permanencia abierta | 13.351 |
| Una permanencia cerrada | 368 |
| Varias permanencias cerradas | 2 |
| Reinhumados actualmente abiertos | 84 |
| Fallecidos con múltiples abiertas | 10 |

El esquema confirma que `FECHA_EXHUMACION` es nullable en la misma fila de
`DET_INHUMADOS`; las filas cerradas y los 86 fallecidos con más de una fila
confirman que el historial conserva permanencias separadas. La regla aplicada
por la migración es por ello: una fila abierta conserva al fallecido como
actual, incluso cuando existan filas cerradas anteriores; sin abiertas, la
última fecha de exhumación produce el único egreso definitivo.

El control de igualdad en una misma fila cerrada devolvió cero casos:

```sql
SELECT COUNT(*) AS FECHAS_IGUALES_CERRADAS
FROM DET_INHUMADOS
WHERE FECHA_INHUMACION = FECHA_EXHUMACION
  AND FECHA_EXHUMACION IS NOT NULL;
```

Los 24 empates históricos ya documentados son entre máximos agregados de
fechas, no filas cerradas con ambas fechas iguales. No se usarán para decidir
el estado: la presencia de una fila abierta es la regla canónica. Las diez
múltiples abiertas se detectan como anomalía y cuentan una sola vez como
actuales, sin publicarse claves individuales.

## Medición inicial

La consulta canónica de resumen para enero-marzo de 2026 se ejecutó tres veces
contra la base de lectura: 50,27 ms (primera ejecución), 19,29 ms y 19,07 ms;
promedio 29,54 ms. El resultado fue una sola fila. No se agregó ningún índice:
la medición inicial no lo justifica y el plan de los procedimientos deberá
revisarse después de aplicar la migración en la base de prueba.

## Validación posterior a la migración

Fecha de ejecución: 2026-11-08. La migración se encontraba aplicada en la base
de prueba de lectura. Se contrastaron los procedimientos con la consulta
canónica para enero-marzo de 2026:

| Fuente | Inhumaciones | Exhumaciones | Variación neta | Actualmente inhumados |
| --- | ---: | ---: | ---: | ---: |
| `ESTADISTICAS_INHUMACIONES_RES` | 46 | 3 | 43 | 13.435 |
| Consulta canónica agrupada por `COD_INHUMADO` | 46 | 3 | 43 | 13.435 |

`ESTADISTICAS_INHUMACIONES_EVOL` devolvió, en orden, enero (26, 3), febrero
(20, 0) y marzo (0, 0). El último registro confirma que el calendario mensual
incluye meses sin movimientos. Un rango que cruza años devolvió diciembre de
2025 (41, 0) antes de enero de 2026 (26, 3), sin alterar la cronología.

El contraste canónico contabilizó 13.425 fallecidos con una sola fila abierta,
370 cerrados definitivamente y 10 con múltiples filas abiertas; los 13.435
actuales corresponden a fallecidos distintos, de modo que la anomalía se
incluye una única vez y no genera exhumación definitiva.

Se midieron tres ejecuciones de cada procedimiento para enero-marzo de 2026:
el resumen promedió 16,67 ms (mínimo 15,74 ms, máximo 18,32 ms) y la evolución
60,00 ms (mínimo 58,48 ms, máximo 61,08 ms). `isql` informó los planes
`PLAN (ESTADISTICAS_INHUMACIONES_RES NATURAL)` y
`PLAN (ESTADISTICAS_INHUMACIONES_EVOL NATURAL)`. No se agregó índice: los
tiempos son adecuados y no hay evidencia de que un índice nuevo sea necesario
ni de que no resulte redundante.
