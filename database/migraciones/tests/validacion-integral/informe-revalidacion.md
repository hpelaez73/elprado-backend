# Informe de revalidación SQL (M55A)

**Decisión: GO**, aprobada expresamente por el solicitante el 2026-12-27, con H08 como riesgo abierto. Los motores SQL central y cliente corregidos pueden usarse como base para construir la publicación y el ejecutor .NET.

Fecha: 2026-12-27. Reemplaza al **NO-GO** de [informe-final.md](informe-final.md), que se conserva como registro histórico.

## Alcance de la decisión

La decisión se refiere a los motores SQL. No evalúa el servicio de publicación, el ejecutor, la reconciliación ni el flujo real de baseline, que todavía no existen.

El criterio acordado es que no queden casos críticos pendientes ni defectos críticos o altos sin resolver. Se cumple: los 30 casos pasan y los defectos H01, H02, H04, H06, H10, H11, H12, H13 y H14 están corregidos. **H08 sigue abierto como riesgo**: la causa de la corrupción de una copia de `MIG_DEV` continúa sin diagnosticar.

## Resultados

| Ronda | Casos | PASS | FAIL | Bases |
|---|---|---:|---:|---|
| 1 | M55A-01 a 11 | 11 | 0 | `MIG_*` y auxiliares nuevas |
| 2 | M55A-12 a 18 | 7 | 0 | `MIG_DEV` y fixtures CM1 nuevas |
| 3 | M55A-19 a 26 | 8 | 0 | `MIG_DEV`, `MIG_PROD_A`, `MIG_PROD_B` |
| 4 | M55A-27 a 30 | 4 | 0 | `MIG_REPOSITORIO` y las tres cliente |
| **Total** | | **30** | **0** | |

Las Rondas 3 y 4 se ejecutaron completas dos veces seguidas con el mismo resultado. Tras corregir H14 se repitieron los casos centrales y ambas rondas. Esa vez M55A-24 no pudo ejecutarse en `MIG_DEV`, porque otra aplicación la tenía abierta, y se comprobó en un juego auxiliar. El detalle está en [resultados.md](resultados.md#corrección-de-h14-2026-12-27).

## Defectos corregidos

| ID | Corrección | Evidencia |
|---|---|---|
| H06 | El hash oficial cambia o se elimina sólo si lo declara la última publicación del objeto. | M55A-30, `integridad.sql` |
| H01 | Las auditorías se aceptan sólo en la transacción que crea la publicación; un detalle no entra ni sale de un script publicado. | M55A-28, M55A-08, `integridad.sql` |
| H14 | Publicar y escribir detalles bloquean la fila del script: una transacción simultánea ya no puede cambiar lo publicado. Se encontró en esta revalidación, fuera de los 30 casos. | `M55A-Concurrencia` |
| H04 | El identificador de auditoría es un entero positivo, igual al del cliente. | M55A-27, M55A-29, `integridad.sql` |
| H02 | La auditoría omite sólo los objetos del inventario interno, por tipo y nombre. | M55A-14, `client-suite.sql`, `client-inventario-interno.sql` |
| H12 | El entorno se configura una vez y es requisito de la baseline. | M55A-27, `client-suite.sql` |
| H10 | Los procedimientos de bloqueo tienen sus privilegios; al usuario le alcanza con `EXECUTE`. | M55A-24, `client-privilegios-*.sql` |
| H11 | Ambos motores aceptan sólo el UUID en minúsculas. | M55A-27, ambas suites |
| H13 | `MIG_REPOSITORIO` se reinstaló con el código vigente. | M55A-29 |

También se cerró la limitación de M55A-12: ahora comprueba `CREATE`, `ALTER` y `DROP` de los ocho tipos.

Para confirmar que las pruebas detectan estos defectos, se retiró cada regla de a una en copias temporales: las 27 variantes hicieron fallar la prueba correspondiente.

## Riesgos y limitaciones

- **H08, abierto.** No se reprodujo y `gfix -v -full -n` no informó errores en las cuatro bases (tras H14 no pudo repetirse en `MIG_DEV`), pero sin conocer la causa podría repetirse. Conviene tener respaldos verificados antes de operar sobre bases reales.
- **Hash oficial:** la base no puede exigir que toda publicación actualice su hash. Debe comprobarlo el servicio de publicación.
- **Restauración de backups:** los números de transacción se reinician y podrían coincidir con los de una publicación todavía `PENDIENTE`. Riesgo residual aceptado en el diseño.
- **Sin script de actualización:** los instaladores sirven sólo para bases sin motor. El solicitante confirmó que no hay instalaciones fuera de las bases de prueba.
- **Usuarios:** los privilegios se probaron con conexiones embebidas; no se validó el inicio de sesión contra el servidor.
- **Baseline y contrato simulados:** la baseline se marcó `INICIALIZADA` por SQL y la Ronda 4 prueba capacidad de representación.
- **Entorno:** Firebird 3.0.10, bases pequeñas y una sola máquina. No se midió rendimiento.

El código .NET debe contemplar que el perdedor de una carrera, por el bloqueo de deploy o por un script que se está publicando, puede recibir SQLSTATE 40001 y no la excepción propia del motor. Debe reintentar con una transacción nueva.

## Identidad de lo validado

Commit `c2412a6e1acfdb0f579303d2a3e5e2bab23bee71` más las correcciones de este change, aún sin commit. SHA-256 de los archivos con fin de línea LF:

| Script | SHA-256 |
|---|---|
| `repository/domains.sql` | `ee92b7cfb1a0da214aec20ffa8a06556aab7a9420a2165e998f4b87aab29105d` |
| `repository/exceptions.sql` | `c1adeb956464ff7df2174fd603e70c2bfdb95aac4719af6fecebf86dcf69b7b3` |
| `repository/schema.sql` | `d9df821c5e2d63e1c5cf3d3e5239a1e607ff3c2fdaa72e4d4a43efc8092e3aa0` |
| `repository/triggers.sql` | `b2cc5d1b88d28b249357e38c55b2d91a82303b05895b0216f57041e5411b7d55` |
| `client/domains.sql` | `bec2f19e39dce62816d8c57b702dfa64828ee881259e9e69ed5b446240c8f439` |
| `client/schema.sql` | `532b56ffa82aa3aef75ee5d802ebc53e8159505b9d00f46765eacb7166afd636` |
| `client/procedures.sql` | `6f5abdbde93a3aab2e79e9ccc07465095c38c30d6e14b169219edb2737d714fe` |
| `client/triggers.sql` | `bc49fcec7553884db4b91c65688828f8411ed447778f582cc3a01ae2f395baa1` |
| `client/seed.sql` | `ef363ec44121ad8350086cdda2847b070694e0f0ea504838b9128d7c32fdbaef` |
| `client/grants.sql` | `e8703191f5f37bc380b7c47754d9481a6201eb00eda239d884b5255f4e82c766` |

Las cuatro bases usan página 4096, Dialect 3 e ISO8859_1. Las anteriores se conservan, sin modificar, como `MIG_*.pre-recreate-20261227-1500.FDB`; la de `MIG_REPOSITORIO` previa a H14, como `MIG_REPOSITORIO.pre-recreate-20261227-h14.FDB`.

## Estado final

- Los tres bloqueos están `LIBRE`, sin migraciones, objetos ni privilegios de prueba.
- Permanecen registros que no pueden borrarse: el historial de bloqueos en las bases cliente, auditorías de DDL en `MIG_DEV` y una publicación de prueba `PENDIENTE` en `MIG_REPOSITORIO`, que M55A-28 reutiliza.

Con la decisión aprobada se archivaron `migraciones-motor-sql-cliente` y `migraciones-corregir-hallazgos-motores-sql`, en ese orden, y luego `migraciones-validacion-integral-sql`.
