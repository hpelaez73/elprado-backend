# Resultados de la etapa

## Identidad de ejecución

- Estado: Fase 0 y Rondas 1 a 4 ejecutadas; decisión original **NO-GO** en [informe-final.md](informe-final.md). Tras corregir los motores se repitió la validación: véase la última sección.
- Commit bajo prueba propuesto: `4c2b5bcbd67bfa2221ccdbf355b1c1a8b4cc83b7`.
- Firebird, rutas, aliases, credenciales y bases efectivas: pendientes de verificación previa a Ronda 1.
- Decisión final (2026-12-27): **NO-GO** por H06 (crítico) y H01, H02, H04 y H12 (altos).

## Preflight de Ronda 1

- Fecha de comprobación: 2026-12-12 (America/Argentina/Buenos_Aires).
- Commit comprobado: `4c2b5bcbd67bfa2221ccdbf355b1c1a8b4cc83b7`.
- Cliente disponible: `isql.exe` localizado en la instalación Firebird 3 indicada.
- Configuración externa detectada: las variables requeridas están presentes, pero sus valores no se inspeccionaron ni se registran para evitar exponer secretos.
- Decisión de entorno: las cuatro bases `MIG_REPOSITORIO`, `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B` son las únicas autorizadas para M55A. El requisito previo de prefijo `M55A_*` queda eliminado.
- Preflight ejecutado: **PASS**. Los MCP autorizados y `isql` confirmaron las cuatro rutas bajo `database/`; Firebird 3.0.10, charset ISO8859_1, usuario efectivo SYSDBA y conexión con SQL Dialect 3. No se expusieron credenciales ni se utilizó `mcp-desarrollo`.
- Helpers verificados: **PASS**. Rechazan destinos fuera de la lista, las aserciones fallan con código no nulo y la barrera sincronizó dos procesos independientes.
- No se abrió ninguna conexión ni se modificó ninguna base de datos.

## Estado por ronda

| Ronda | PASS | FAIL | BLOCKED | NOT RUN | PASS PREVIO |
|---|---:|---:|---:|---:|---:|
| 1 | 10 | 1 (M55A-08, revisado) | 0 | 0 | 0 |
| 2 | 7 | 0 | 0 | 0 | 0 |
| 3 | 8 | 0 | 0 | 0 | 0 |
| 4 | 0 | 4 | 0 | 0 | 0 |

Las referencias históricas sólo se registran en `evidencia-previa.md`; ninguna reemplaza la ejecución autorizada de una ronda.

## Ronda 1

- M55A-01: **PASS**. El 2026-12-12 se creó el fixture auxiliar autorizado `MIG_REPOSITORIO_AUX.FDB`, bajo `database/`, con Firebird 3, Dialect 3 y charset UTF8. Se ejecutó `repository/install.sql` y una segunda ejecución de `seed.sql`; el catálogo resultante contiene 12 tablas de usuario, exactamente los entornos `DEV`, `PROD_A` y `PROD_B`, y cero nombres de relaciones, procedimientos o triggers que contengan `JK3` o `STAGING`. La salida fue sanitizada; no se modificó `MIG_REPOSITORIO` ni las tres bases cliente. El fixture se conserva por autorización expresa y no se eliminará sin una nueva autorización.
- M55A-02: **PASS**. `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B` alcanzaron 12 tablas del motor; en las tres se verificaron `DM_MIG_TEXTO_255 = ISO8859_1`, SHA-256/UUID en ASCII, `UQ_DB_MIG_NOMBRE_SCRIPT` y `DDL_AUDITAR_DB`. Tras H08, con autorización se preservó la FDB dañada, se recreó `MIG_DEV` con página 4096, Dialect 3 e ISO8859_1, y se restauraron baseline/datos ficticios antes de instalar el motor. La lectura TCP por `isql` confirmó baseline `PENDIENTE`, versión 1 y dos clientes de baseline. Véanse H07 y H08.
- M55A-03: **PASS**. Tras la corrección autorizada de H09, se creó el fixture limpio `M55A-03-RETRY-AUX.FDB`, se instaló baseline y datos, y `client/install.sql` terminó correctamente con `isql -b`. Las snapshots antes/después de negocio coinciden en SHA-256 (`4EB899077F48455FCDD5C856383FD67AF185871E07D5F9F7AE00BA57CADFF5B2`); una conexión nueva confirmó 12 tablas `DB_`, una fila de configuración y una de bloqueo. La evidencia sanitizada está fuera del repositorio.
- M55A-04: **PASS**. En el mismo fixture, la reinstalación se rechazó de forma segura al intentar crear el dominio existente `DM_MIG_CODIGO` (SQLSTATE 23000) y la conexión nueva mantuvo 12 tablas `DB_`. `M55A-04-autoddl-off.sql` confirmó que el DDL seguido de rollback no persiste con `AUTODDL OFF`; `M55A-04-autoddl-on.sql` confirmó la persistencia con `AUTODDL ON` y el objeto se eliminó. `M55A-04-bail.sql` se detuvo en el error controlado de una tabla inexistente (SQLSTATE 42S02) y no dejó ni el primer ni el segundo objeto de prueba. |
- M55A-05: **PASS**. La configuración inicial fue `PENDIENTE`; el intento de adquirir con el UUID de prueba fue rechazado. Desde una conexión independiente, el bloqueo seguía `LIBRE`, sin propietario, y no existía historial para esa operación.
- M55A-06: **PASS**. `integridad.sql` se ejecutó con `SET BAIL ON` sobre `MIG_REPOSITORIO_AUX.FDB`; verificó los rechazos negativos de PK, FK, CHECK y UNIQUE y la conservación de estados válidos. Una conexión independiente confirmó exactamente 3 entornos y la publicación de prueba válida.
- M55A-07: **PASS**. `client-suite.sql` verificó los negativos de FK, UNIQUE y CHECK y sus aserciones completaron con `SET BAIL ON`. Desde una conexión nueva, la baseline quedó `INICIALIZADA`, el bloqueo `LIBRE` y las dos migraciones de prueba fueron las esperadas.
- M55A-08: **revisado a FAIL el 2026-12-27**: M55A-28 reprodujo H01 en dos variantes que esta ejecución no había probado. Registro original: PASS. La sección de inmutabilidad de `integridad.sql` consolidó una publicación y rechazó insertar auditorías incompatibles o posteriores, reasignarlas y agregar detalles al contenido oficial. H01 no se reprodujo.
- M55A-09: **PASS**. La segunda semilla central no duplicó entornos; las restricciones cliente rechazaron UUID, script oficial y asociación de auditoría repetidos conforme a la política documentada.
- M55A-10: **PASS**. El fixture de historial registró ALTA, MODIFICACION y BAJA para el mismo objeto y una omisión; la conexión independiente confirmó una fila por cambio y una omisión asociada.
- M55A-11: **PASS**. `HASH_LOCAL`, `HASH_ACTUAL` y `HASH_OFICIAL` permanecieron independientes al cambiar el actual; la ausencia exigió actual nulo y rechazó la combinación inválida. H06 no se reprodujo en esta prueba inicial.

## Ronda 2

- M55A-12: **PASS**. En `MIG_DEV`, el fixture reversible `M55A-12-auditoria-ddl.sql` comprobó eventos `CREATE` para tabla, vista (incluido `RECREATE`), procedimiento, trigger, dominio, excepción, índice y secuencia. Los eventos conservaron `NOMBRE_CHANGE = migraciones-validacion-integral-sql`; una conexión nueva confirmó la limpieza de los objetos `M55A12_*`.
- M55A-13: **PASS**. En `MIG_DEV`, `M55A-13-rollback.sql` creó `M55A13_ROLLBACK` con `AUTODDL OFF` y revirtió la transacción. Una conexión nueva confirmó cero objetos y cero auditorías residuales; un DDL sintácticamente inválido fue rechazado por `isql` sin efectos.
- M55A-14: **PASS CON H02 CONFIRMADO**. En `MIG_DEV`, `M55A-14-exclusiones.sql` verificó exclusión exacta, por prefijo y por descarte explícito; los tres objetos quedaron `EXCLUIDO` en el inventario canónico y sin auditoría. Los cuatro nombres con prefijo `DB_`, `SPDB_`, `EX_` y `DDL_` tampoco se auditaron, pero el inventario los clasificó `SOPORTADO`; el objeto de control se auditó. El fixture terminó sin errores con `isql -b` y limpió sus ocho tablas y las reglas temporales. La divergencia queda registrada como H02; no se modificó el motor durante esta validación.
- M55A-15: **PASS**. Dos conexiones independientes a `MIG_DEV` ejecutaron `M55A-15-sesion-a.sql` y `M55A-15-sesion-b.sql` con `isql -b` sin errores. En la primera, `EN_MIGRACION` y `OPENSPEC_CHANGE` sobrevivieron al `ROLLBACK` y luego quedaron nulos tras `SPDB_DESACTIVAR_EN_MIGRACION`; la segunda no heredó ninguno de los dos contextos.
- M55A-16: **PASS**. El 2026-12-23 se crearon fixtures auxiliares nuevas bajo `cm1-fixtures-final-20261223`, sin modificar las cuatro bases autorizadas. La verificación de integración confirmó `SPDB_LISTAR_OBJETOS_CANONICOS` y `SPDB_ELEMENTOS_OBJETO` en las tres. La regresión `MetadatosFirebirdTests` se ejecutó secuencialmente y completó 10/10 pruebas: 25 hashes iguales en las tres fixtures, para los 8 tipos soportados y sin objetos `NO_SOPORTADO`. Durante el diagnóstico se corrigió la clasificación como internos de los cuatro objetos de historial de bloqueos y la lectura UTF-8 de `RDB$MESSAGE`; no se modificó ningún motor instalado fuera de las fixtures auxiliares.
- M55A-17: **PASS**. En `MIG_DEV`, el test transaccional creó y alteró `M55A17_DIVERGENTE`; el hash CM1 recalculado cambió, mientras los valores persistidos `HASH_LOCAL`, `HASH_ACTUAL` y `HASH_OFICIAL` conservaron la referencia inicial. La modificación exclusiva del valor corriente de `M55A17_SECUENCIA` no modificó su hash. El rollback revirtió ambos objetos y el registro de hash; una conexión independiente confirmó cero objetos, secuencias y registros residuales.
- M55A-18: **PASS**. En `MIG_DEV`, el test transaccional clasificó `DB_CONFIGURACIONES` como interno, una tabla con regla exacta como excluida y una tabla ordinaria como soportada. La tabla con constraint `INTEG_765432` quedó `NO_SOPORTADO`; el extractor rechazó calcular su hash con el diagnóstico de constraint ambigua. El rollback y una conexión independiente confirmaron cero tablas y reglas temporales residuales.

## Cierre provisional de Ronda 2

- Casos M55A-12 a M55A-18: **7 PASS, 0 FAIL, 0 BLOCKED**.
- H02 permanece confirmado: los prefijos que omite el trigger de auditoría no coinciden con la clasificación CM1; M55A-18 confirmó que el inventario sí emite diagnóstico explícito para el caso ambiguo `INTEG_`.
- Decisión provisional: **NO DECIDIDO**. La Ronda 3 requiere autorización explícita antes de sus pruebas de concurrencia, bloqueos y atomicidad.

## Intento de Ronda 3 (2026-12-23, superado por la ejecución del 2026-12-27)

- Preflight: **PASS**. El 2026-12-23 se verificaron mediante `isql` Firebird, Dialect 3, charset y usuario efectivo, con salida sanitizada, sobre `MIG_REPOSITORIO`, `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B`.
- M55A-19: **BLOCKED**. Antes de iniciar los dos procesos concurrentes, la comprobación independiente encontró `ESTADO_BASELINE = PENDIENTE` y `VERSION_BASELINE` nula en las tres bases cliente autorizadas. `SPDB_ADQUIRIR_BLOQUEO_DEPLOY` exige `INICIALIZADA`; no se alteró ninguna base ni se simuló la inicialización funcional fuera de alcance.
- Decisión provisional: **NO DECIDIDO**. Las pruebas M55A-19 a M55A-26 quedan detenidas hasta disponer de un baseline inicializado autorizado o de una instrucción explícita para preparar un fixture reversible que valide sólo la capacidad.

## Ronda 3

- Fecha: 2026-12-27. Commit: `3ecfdcddef56f19fe127a609270076557207d6b3`, más el harness `M55A-Ronda3/Program.cs` reescrito en el working tree. Los motores no se modificaron.
- Precondición: las tres bases cliente ya estaban `INICIALIZADA` desde el 2026-12-23 20:58, después del bloqueo registrado. Es compatible con `M55A-19-preparar-baseline.sql`, aunque no consta su salida. `VERSION_BASELINE` sigue nula: es una simulación para probar capacidad y no certifica el flujo de baseline.
- Procedimientos de bloqueo y trigger de inmutabilidad instalados: idénticos en las tres bases y concordantes con `client/procedures.sql` y `client/schema.sql`.
- El harness anterior se reemplazó porque no cubría la matriz: M22 esperaba el rechazo de una recuperación válida, M20 cerraba la conexión normalmente, M19/M23 no demostraban solapamiento, M25 omitía historial de migración y hashes, y faltaba M24.
- Ejecución: una primera corrida dio 7 PASS y FAIL en M55A-24, porque a la prueba le faltaba conceder `USAGE` sobre las excepciones. Corregido el harness, dos corridas completas consecutivas dieron 8/8 PASS.
- M55A-19: **PASS**. Un propietario y un evento en cada uno de los tres modos transaccionales, con solapamiento demostrado.
- M55A-20: **PASS**. El bloqueo confirmado sobrevivió a la terminación abrupta del proceso; el no confirmado desapareció.
- M55A-21: **PASS**. Liberación ajena, nula o repetida rechazada sin cambios.
- M55A-22: **PASS**. Todos los requisitos de recuperación exigidos; evento durable sólo al confirmar.
- M55A-23: **PASS**. Exactamente una recuperación confirmada en cada modo.
- M55A-24: **PASS CON H10 CONFIRMADO**. H03 no se reprodujo con la instalación por defecto. Los principales se probaron con conexiones embebidas, que fijan `CURRENT_USER` sin autenticación de servidor: validan privilegios SQL, no el inicio de sesión.
- M55A-25: **PASS**. Rollback sin efectos parciales, con control positivo confirmado.
- M55A-26: **PASS**. Bloqueos simultáneos con el mismo UUID, sin interferencia entre bases.

Observación para el ejecutor .NET: en una carrera solapada el perdedor recibe SQLSTATE 40001 (conflicto de actualización), no `EX_MIG_BLOQUEO_ACTIVO` ni `EX_MIG_BLOQUEO_IDENTIDAD`. Debe tratar ambos como conflicto de bloqueo.

## Cierre provisional de Ronda 3

- Casos M55A-19 a M55A-26: **8 PASS, 0 FAIL, 0 BLOCKED**.
- Estado final desde conexión independiente: tres bloqueos `LIBRE`, sin tablas, auditorías, migraciones, hashes ni privilegios de prueba; `gfix -v -full -n` sin errores en `MIG_DEV`. Los eventos de historial de las corridas permanecen por ser inmutables: 90 en `MIG_DEV` y 6 en cada `MIG_PROD_*`.
- Decisión provisional: **NO DECIDIDO**. La Ronda 4 requiere autorización explícita. H02 y H10 deben resolverse o aceptarse antes de un GO.

## Ronda 4

- Fecha: 2026-12-27. Commit: `3ecfdcddef56f19fe127a609270076557207d6b3`, más el harness nuevo `M55A-Ronda4/Program.cs` en el working tree. Los motores no se modificaron.
- Alcance: simulación de capacidad con transacciones simultáneas en `MIG_REPOSITORIO` y `MIG_DEV`, siempre terminadas en rollback; `MIG_PROD_A` y `MIG_PROD_B` sólo se leyeron. No certifica publicación ni ejecución.
- Ejecución: la primera corrida incluyó dos incumplimientos falsos en el historial de M55A-30, causados por el relleno de `CHAR(64)` en la comparación. Corregido el harness, dos corridas completas consecutivas dieron resultados idénticos.
- M55A-27: **FAIL**. La correspondencia de operación y script funciona; H04, H11 y H12 confirmados.
- M55A-28: **FAIL**. La selección exacta y la conservación de auditorías posteriores funcionan; H01 confirmado en dos variantes.
- M55A-29: **FAIL**. Hashes y tipos técnicos compatibles y sin truncamientos; H05 no reproducido; H13 confirmado.
- M55A-30: **FAIL**. El historial se representa en ambas bases, pero H06 queda confirmado: el hash oficial central no puede evolucionar ni darse de baja.

## Cierre provisional de Ronda 4

- Casos M55A-27 a M55A-30: **0 PASS, 4 FAIL, 0 BLOCKED**.
- Estado final: recuentos idénticos antes y después desde conexiones nuevas; `gfix -v -full -n` sin errores en las cuatro bases.
- Evaluación provisional: **criterio de NO-GO cumplido**. H06 impide publicar cualquier cambio posterior al alta de un objeto. También siguen abiertos H02 (alto) y H10 (medio, o alto según el principal del ejecutor).
- Se requiere autorización para el informe final (6.1 y 6.2) y para corregir los motores, que está fuera del alcance de este change.

## Cierre provisional de Ronda 1

- Casos M55A-01 a M55A-11: **11 PASS, 0 FAIL, 0 BLOCKED** al cierre original; M55A-08 se revisó a FAIL el 2026-12-27.
- Commit validado: `4c2b5bcbd67bfa2221ccdbf355b1c1a8b4cc83b7` más la corrección autorizada de H09 en `database/migraciones/client/procedures.sql`.
- Evidencia sanitizada: resultados de `isql` y hashes de snapshots conservados fuera del repositorio en directorios temporales de M55A-03 y M55A-04; no contienen credenciales.
- Fixtures conservados: `MIG_REPOSITORIO_AUX.FDB`, `M55A-03-CLIENTE-AUX.FDB` y `M55A-03-RETRY-AUX.FDB`. No se eliminaron ni recrearon FDB existentes; la limpieza requiere autorización expresa.
- Hallazgos: H01 y H06 no se reprodujeron en esta ronda; H07 y H08 mantienen su registro histórico; H09 quedó mitigado y cubierto por la repetición de M55A-03.
- Decisión provisional: **NO DECIDIDO**. La Ronda 1 no habilita GO/NO-GO; se requiere autorización antes de Ronda 2.

## Revalidación tras la corrección (2026-12-27)

- Código: commit `c2412a6e1acfdb0f579303d2a3e5e2bab23bee71` más el change `migraciones-corregir-hallazgos-motores-sql`, sin commit. Firebird 3.0.10.
- Recreación autorizada expresamente por el solicitante. Las cuatro FDB se renombraron a `MIG_*.pre-recreate-20261227-1500.FDB`, con SHA-256 idéntico antes y después, y se crearon bases nuevas (página 4096, ISO8859_1).
- Verificación desde conexión nueva: entornos `DEV`, `PROD_A` y `PROD_B`; textos ISO8859_1 y UUID ASCII; 17 privilegios concedidos a procedimientos y ninguno de ejecución a `PUBLIC`.

| Caso | Base | Resultado |
|---|---|---|
| M55A-01 | `MIG_REPOSITORIO` | PASS. 12 tablas, 7 triggers, 3 entornos tras repetir la semilla, sin JK3 ni staging. |
| M55A-02 | Tres cliente | PASS. 12 tablas, 44 objetos internos y auditoría activa en cada una. |
| M55A-03 | Auxiliar | PASS. Snapshot de negocio idéntico antes y después de instalar. |
| M55A-04 | Auxiliar | PASS. La reinstalación se rechaza en el primer dominio; `AUTODDL` y `BAIL` se comportan como antes. |
| M55A-05 | `MIG_DEV` | PASS. Ejecutado antes de configurar el entorno. |
| M55A-06, 08 | Auxiliar | PASS. `suite.sql` completa. |
| M55A-07, 09, 10, 11 | Auxiliar | PASS. `client-suite.sql` y `M55A-10-11-historial-hashes.sql`. |
| M55A-12 | `MIG_DEV` | PASS. 24 combinaciones de evento y tipo. |
| M55A-13, 14, 15 | `MIG_DEV` | PASS. Sin objetos de prueba al terminar. |
| M55A-16 | Tres fixtures nuevas | PASS. Los 25 hashes documentados no cambiaron. |
| M55A-17, 18 | `MIG_DEV` | PASS. |
| M55A-19 a 26 | Tres cliente | PASS 8/8, dos corridas consecutivas. |
| M55A-27 a 30 | Las cuatro | PASS 4/4, dos corridas consecutivas. |

- Un DDL de un usuario que no es propietario se confirma y se audita sin conceder permisos al trigger.
- `gfix -v -full -n` sin errores en las cuatro bases. H08 no se reprodujo, pero su causa sigue sin diagnosticar.
- La suite `ElPrado.Migraciones.Api.Tests` dio 68/68 en una de tres corridas. En dos falló una sola prueba; en la que se identificó fue `AgentSignalRIntegrationTests.Real_https_hub_supports_authenticated_presence_ping_and_disconnect`, por tiempo de espera agotado. No usa los motores SQL y este change no modifica código .NET productivo.
- Prueba adicional, en base auxiliar: una transacción SNAPSHOT abierta antes de confirmarse la publicación pudo agregar un detalle, borrar otro y cambiar la cabecera del script publicado. Se registró como H14 (alto).
- Decisión en ese momento: se mantuvo el **NO-GO** por H14.

## Corrección de H14 (2026-12-27)

- Cambio: `BI_DB_PUBLICACIONES` y `BIUD_DB_SCRIPTS_MIG_OBJ` bloquean la fila del script. El motor cliente no cambió.
- `MIG_REPOSITORIO` se recreó con autorización. La anterior se conserva como `MIG_REPOSITORIO.pre-recreate-20261227-h14.FDB`, con SHA-256 idéntico. Las bases cliente no se recrearon.

| Prueba | Base | Resultado |
|---|---|---|
| `M55A-Concurrencia`, motor anterior | Auxiliar | 42 de 90 casos: reproduce H14. |
| `M55A-Concurrencia`, motor corregido | Auxiliar | PASS 90/90, tres corridas. |
| `M55A-Concurrencia`, cuatro variantes sin parte del bloqueo | Auxiliares | Todas fallan, como corresponde. |
| M55A-01 | `MIG_REPOSITORIO` | PASS. 12 tablas, 7 triggers, 3 entornos tras repetir la semilla, sin JK3 ni staging. |
| M55A-06, 08 | Auxiliar | PASS. `suite.sql` completa. |
| M55A-27 a 30 | Las cuatro | PASS 4/4, dos corridas consecutivas. |
| M55A-19 a 26 | Tres cliente | 7/8 en dos corridas. M55A-24 no pudo ejecutarse: exige acceso exclusivo a `MIG_DEV` y otra aplicación la tenía abierta. |
| M55A-19 a 30 | Juego auxiliar nuevo | PASS 12/12, incluido M55A-24. |

- M55A-24 ya había pasado sobre `MIG_DEV` con el mismo motor cliente en la revalidación anterior.
- `gfix -v -full -n` sin errores en `MIG_REPOSITORIO`, `MIG_PROD_A` y `MIG_PROD_B`. En `MIG_DEV` no pudo repetirse por la misma conexión ajena.
- Decisión: **GO**, aprobada por el solicitante el 2026-12-27, con H08 como riesgo abierto. Véase [informe-revalidacion.md](informe-revalidacion.md).
