# Informe de fechas y reconexión SignalR

Fecha: 2026-12-27. Change `migraciones-corregir-fechas-utc-y-diagnosticar-signalr`. Complementa a [informe-revalidacion.md](informe-revalidacion.md), que no se modifica: los motores validados allí usaban los nombres `_UTC`.

## Resultado

- **Fechas:** los dos motores guardan hora argentina y sus nombres ya no dicen UTC. `M55A-Fechas` pasa con los motores nuevos y falla con los de `31fa182`.
- **Regresión:** M55A-01 a M55A-30 y la prueba de concurrencia pasan en bases auxiliares.
- **SignalR:** la causa de la falla intermitente quedó confirmada y corregida en el Agent. Antes fallaron 18 de 30 corridas válidas; después, 0 de 30.
- **H08 sigue abierto.** Este trabajo no investigó la corrupción de la copia de `MIG_DEV`.

## Entorno

| Dato | Valor |
|---|---|
| Commit base | `012ca8d`, más los cambios de este change sin commit |
| Firebird | 3.0.10, puerto 3050 |
| .NET | Runtime 7.0.20, SDK 11.0.101 |
| Zona horaria | `Argentina Standard Time` |
| Fuente de hora | `time.windows.com`, sincronizada a las 21:02:41, servicio activo antes y después de las pruebas de fechas |
| Diferencia externa | −0,04 s con `time.windows.com` (21:02) y −0,05 s con `pool.ntp.org` (21:09) |
| Firebird y equipo | −0,018 s |

Al comenzar, Windows figuraba sin sincronizar y con 1,4 s de diferencia. Un administrador inició el servicio y resincronizó antes de las pruebas de fechas. El servicio tiene inicio manual y puede volver a detenerse.

## Bases usadas

Todas son nuevas y están fuera de `database/`, en `artifacts/juego/database/`: auxiliares `AUX_*` y un juego auxiliar con los nombres `MIG_REPOSITORIO`, `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B`. Las bases de los motores anteriores están en `artifacts/viejo/database/`. Las cuatro bases `MIG_*` del proyecto no se usaron en estas pruebas.

## Recreación posterior de las bases del proyecto

Autorizada expresamente por el solicitante el 2026-12-27, después de las pruebas.

| Base | Estado |
|---|---|
| `MIG_REPOSITORIO` | Recreada, con los tres entornos |
| `MIG_DEV`, `MIG_PROD_A`, `MIG_PROD_B` | Recreadas, con baseline ficticia, entorno configurado y estado `INICIALIZADA` |

Las anteriores se conservan como `MIG_*.pre-recreate-20261227-fechas.FDB`, con SHA-256 idéntico. Las cuatro nuevas no tienen columnas `_UTC` y `gfix -v -full -n` no informó errores. No se repitió la regresión sobre ellas.

## Fechas

| Comprobación | Resultado |
|---|---|
| Rechazo de nombres que no son `AUX_*` | Ejecutada, PASS |
| Control negativo con los motores de `31fa182` | Ejecutada: falla, como se esperaba |
| Catálogo: 11 fechas en el central y 10 en el cliente, sin `_UTC` | Ejecutada, PASS |
| Fechas generadas e informadas, y DDL directo auditado | Ejecutada, PASS |
| Ida y vuelta desde .NET de las tres fechas informadas | Ejecutada, PASS |
| Hora repetida (2009-03-14 23:30): se informa ambigua, con sus dos instantes | Ejecutada, PASS |
| Hora inexistente (2008-10-19 00:30): se informa sin instante UTC | Ejecutada, PASS |
| `Local` y `Unspecified` se rechazan antes de llegar a la base | Ejecutada, PASS |
| Fecha de los hashes según D8, sin triggers nuevos | Ejecutada, PASS |
| Respaldo y restauración con `gbak`, ambos motores | Ejecutada, PASS: fechas idénticas |

La primera corrida con los motores nuevos dio FAIL por un error de la prueba: la consulta del catálogo agregaba un espacio a las columnas sin valor predeterminado. El catálogo era correcto. Se corrigió la consulta y se repitieron ambos controles.

## Regresión M55A

| Casos | Resultado |
|---|---|
| M55A-01 a M55A-15 | Ejecutados, PASS |
| M55A-16 a M55A-18 | Ejecutados, 12/12 pruebas; los 25 hashes coinciden con los documentados |
| M55A-19 a M55A-26 | Ejecutados, 8/8 |
| M55A-27 a M55A-30 | Ejecutados, 4/4 |
| `M55A-Concurrencia` | Ejecutada sola, 90/90 |
| `suite.sql`, `client-suite.sql`, bloqueo, privilegios e inventario | Ejecutados con `isql -b`, PASS |

En `M55A-19-preparar-baseline.sql`, Ronda 3 y Ronda 4 sólo cambiaron nombres. `integridad.sql` suma dos rechazos: cambiar la fecha de confirmación al consolidar y cambiar la de consolidación después.

## Diagnóstico SignalR

Se ejecutó un proceso por vez, con la solución compilada. Las esperas se midieron desde el aborto, con reloj monotónico.

| Serie | Corridas válidas | Fallas | Esperas medidas (s) | Reconexión (s) |
|---|---:|---:|---|---|
| Antes, aislada | 20 | 12 | ~2, 4, 8 y 16 | 27,3 a 29,7 en las correctas |
| Antes, suite API | 10 | 6 | ~2, 4, 8 y 16 | 26,8 a 29,9 en las correctas |
| Después, aislada | 20 | 0 | ~1, 2, 4 y 8 | 13,1 a 17,4 |
| Después, suite API | 10 | 0 | ~1, 2, 4 y 8 | 13,3 a 17,1 |

Criterio de D6:

1. **Cumplido.** Todos los intervalos están dentro del ±20 % de 2, 4, 8 y 16 s, con una tolerancia de medición de 0,05 s.
2. **Cumplido.** Las 18 fallas ocurrieron en la espera de reconexión (línea 145; era la 132 antes de agregar los registros), al vencer los 30 s y antes del cuarto intento.
3. **Cumplido.** La conexión abortada era la vigente, hubo intentos después del aborto y el Agent no estaba registrado al vencer el plazo.

**Causa:** el Agent no reiniciaba la espera al conectarse. El fallo inicial de la prueba alargaba la reconexión siguiente a 2 + 4 + 8 + 16 s, entre 24 y 36 s, contra un plazo de 30 s.

**Corrección:** `RunAsync` vuelve a la espera base al establecer una conexión. La prueba determinista `AgentReconnectDelayTests` dio 1, 2, 4, 8, 16 con el comportamiento anterior y 1, 1, 2, 4, 8 con el corregido. También comprueba el crecimiento hasta 60 s y que el reemplazo y el rechazo siguen siendo terminales. No cambiaron el plazo ni las aserciones.

**Corrida excluida:** la aislada 14 falló a los 0,6 s con un 401, sin llegar a la reconexión. Coincidió con el ajuste de hora, que atrasó el reloj 1,45 s: el token recién emitido quedó con fecha futura y la API no admite diferencias (`ClockSkew = 0`). La explicación se apoya en los horarios del registro de Windows; no se reprodujo. Se reemplazó por una corrida adicional, que pasó. Contándola, la serie anterior tuvo 19 fallas en 31.

## Suites .NET y E2E

| Suite | Resultado |
|---|---|
| API | 72/72. 59 comprueban algo; 13 terminan sin comprobar nada por falta de fixtures o conexión |
| Esas 13, por separado con fixtures y conexión auxiliares | Ejecutadas, 13/13 |
| Agent | Ejecutada, 19/19 |
| `Test-MigracionesE2E.ps1` | Ejecutada, PASS en E01, E05 (tres reconexiones), E06 y E14 |

El E2E falló dos veces antes de pasar, por configuración. La API exige `ConnectionStrings:MigrationRepository` y el Agent `ConnectionStrings:LocalDatabase`; el script es anterior a esos requisitos y no las define. Se informaron como variables de entorno, con bases auxiliares, sin modificar el script. En el segundo intento, lanzado desde Git Bash, tampoco se cerró la API; al lanzarlo desde PowerShell el cierre fue correcto.

## Limitaciones

- La verificación del reloj vale para este equipo y este momento. No cubre los servidores reales.
- Una hora repetida guardada en `TIMESTAMP` no permite saber a cuál de los dos instantes corresponde.
- No se identificó la otra falla aislada que menciona el informe previo, y no se atribuye a esta causa.
- Un salto del reloj hacia atrás puede hacer que la API rechace tokens recién emitidos. Queda fuera de este change.
- `artifacts/` no se versiona: los TRX y registros de las corridas sólo están en este equipo.

## Condiciones antes de usar datos reales

1. Verificar zona y sincronización en cada servidor Firebird, según el [README](../../README.md).
2. Instalar el motor en bases nuevas: no existe una migración desde las columnas `_UTC`.
3. Interpretar las fechas de bases anteriores según el README antes de copiarlas.
4. Contar con respaldos verificados mientras H08 siga abierto.
5. Aplicar la regla de fechas para .NET en la publicación y el ejecutor, que todavía no existen.

## Identidad de lo validado

SHA-256 de los scripts con fin de línea LF:

| Script | SHA-256 |
|---|---|
| `repository/domains.sql` | `ae7b70c06a338ac04011f1ab775fa375aee5cdeeca4bf471e09570010a29bf5c` |
| `repository/exceptions.sql` | `c1adeb956464ff7df2174fd603e70c2bfdb95aac4719af6fecebf86dcf69b7b3` |
| `repository/install.sql` | `281f7d3946bd22c45a620474a43afdc95fd44ed00934d9ab930e93802c55dbec` |
| `repository/schema.sql` | `a399bea06fb65c3c0204b2393fcad84e88663093cb9039123c22a51038aea9d4` |
| `repository/seed.sql` | `5eb829d78ade080bf7790605b02272c963c2402416df3fba6bcab36ed867de47` |
| `repository/triggers.sql` | `cca94ac0c89222997ab2f3a6dac57801b70a848a8a709659810a734fdc027a40` |
| `client/domains.sql` | `6f8828d2acd116779eb3ea078308385eb31f6ef09f3c8de337b4b7378154c6b3` |
| `client/exceptions.sql` | `5e4071fa97b77aa38715139f10da509d0e8bd8899e271654ee1ca4d36263013b` |
| `client/grants.sql` | `e8703191f5f37bc380b7c47754d9481a6201eb00eda239d884b5255f4e82c766` |
| `client/install.sql` | `54949c4cc2c2fcf02e3067b6fb6ebf80bb0d128d8c8aeb435ee19575fab5270d` |
| `client/procedures.sql` | `04ccd5008e0d67c517d8b4e2eaa45c75c7ea064fe9219033251c09833bf7d325` |
| `client/schema.sql` | `e5e4707a99595f4f6d4a7aa9d94ef49ac1c0633eac2ecf704bb328107190734d` |
| `client/seed.sql` | `ef363ec44121ad8350086cdda2847b070694e0f0ea504838b9128d7c32fdbaef` |
| `client/triggers.sql` | `bc49fcec7553884db4b91c65688828f8411ed447778f582cc3a01ae2f395baa1` |
