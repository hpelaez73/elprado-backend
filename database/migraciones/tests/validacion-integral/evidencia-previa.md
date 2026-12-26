# Evidencia histórica verificada

| Referencia | Fecha | Evidencia reutilizable | Estado y límite |
|---|---:|---|---|
| `../ejecucion.md` | 2026-12-05 | Instalación central descartable, integridad, semillas idempotentes y ausencia de DML `PUBLIC`. | Evidencia histórica para aspectos de M55A-01, 06, 08–11; no cubre reinstalación ni H01/H06. |
| `../ejecucion.md` | 2026-12-09 | Instalación cliente sobre fixture, preservación comparada, baseline pendiente, trigger activo y suite con `SET BAIL ON`. | Parcial para M55A-02, 03, 05, 07, 12–15; faltan instalación fallida y rollback independiente. |
| `../resultados-metadatos.md` | 2026-12-09 | 25 hashes CM1 idénticos para tres bases equivalentes, creadas independiente/restaurada; Firebird 3.0.10, Dialect 3, ISO8859_1/UTF8. | `PASS PREVIO` de igualdad CM1 de M55A-16, sujeto a regresión; no repetir la batería completa. |
| `../ejecucion.md` y `../client-bloqueo-*.sql` | 2026-12-12 | Adquisición seguida de conflicto, persistencia tras rollback y recuperación básica. | Parcial para M55A-19 a 25; no hubo barrera ni solapamiento demostrado, desconexión ni recuperaciones concurrentes. |

No existe evidencia histórica suficiente para M55A-04, 17–18, 20–23, 26–30 ni las hipótesis H01–H06. La existencia de una tarea OpenSpec completada no se considera prueba ejecutada.
