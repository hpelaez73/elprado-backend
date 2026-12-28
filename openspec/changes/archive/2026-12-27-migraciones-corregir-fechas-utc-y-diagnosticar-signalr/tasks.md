# Tareas

Convención para informar resultados: **ejecutada** (con PASS o FAIL), **omitida** (no se corrió) o **bloqueada** (falta un requisito). Una prueba que termina sin comprobar nada por falta de fixtures se informa como omitida, aunque xUnit la cuente como superada.

## 1. Preparación

- [x] 1.1 Registrar commit, versión de Firebird, zona horaria configurada, fuente de sincronización y diferencia del reloj frente a una referencia externa; verificar zona y reloj por separado según D1, o declarar bloqueadas las pruebas de fechas.
- [x] 1.2 Crear `validacion-integral/M55A-Fechas` según D5; verificar que rechaza nombres que no sean `AUX_*` y que **falla** contra bases auxiliares creadas con los motores de `31fa182`.

## 2. Repositorio central

- [x] 2.1 Quitar `_UTC` de las 11 columnas y del dominio en `repository/domains.sql`, `schema.sql` y `triggers.sql`; verificar que `install.sql` termina sin errores en una base `AUX_*` y que el catálogo no conserva nombres `_UTC`.
- [x] 2.2 Actualizar los nombres en `integridad.sql`; verificar `suite.sql` completa con `isql -b`, incluido el rechazo de cambios en la confirmación y en la consolidación.
- [x] 2.3 Actualizar `database/migraciones/README.md` con el contrato de hora argentina, el procedimiento para verificar zona y reloj (D1), la regla para .NET con horas ambiguas e inexistentes (D3), la lectura de bases anteriores (D4) y quién informa la fecha de los hashes en el orden de publicación (D8); verificar que ningún texto vigente describe estas fechas como UTC.

## 3. Motor cliente

- [x] 3.1 Quitar `_UTC` de las 10 columnas y del dominio en `client/domains.sql`, `schema.sql` y `procedures.sql`, incluida la lista de `SPDB_ES_OBJETO_INTERNO` y la salida de `SPDB_ESTADO_BLOQUEO_DEPLOY`; verificar instalación en una base `AUX_*` y `client-inventario-interno.sql`.
- [x] 3.2 Ejecutar `client-suite.sql`, los scripts de bloqueo y `client-privilegios-*.sql` con `isql -b`; verificar que pasan sin quitar comprobaciones.
- [x] 3.3 Actualizar `client/README.md`, `contrato-central.md` y `sesiones.md` donde corresponda, incluida la responsabilidad sobre la fecha de los hashes locales (D8); verificar los comandos documentados que cambien.

## 4. Verificación del contrato de fechas

- [x] 4.1 Ejecutar `M55A-Fechas` completo en ambos motores, incluidas las fechas generadas, un DDL directo auditado y la ida y vuelta de las tres informadas desde .NET con horas únicas; verificar PASS.
- [x] 4.2 Probar en `M55A-Fechas` la hora ambigua (2009-03-14 23:30), la inexistente (2008-10-19 00:30) y el rechazo de `Local` y `Unspecified`; verificar que ninguna devuelve un instante UTC como cierto, que el registro no cambia y que las demás filas se leen.
- [x] 4.3 Probar la fecha de los hashes en ambos motores: alta omitida, modificación informada y modificación omitida, y en el central el rechazo de un cambio posterior de sólo la fecha; verificar que coincide con D8 sin agregar triggers.
- [x] 4.4 Respaldar y restaurar una base auxiliar de cada motor con `gbak`; verificar que las fechas restauradas son idénticas.

## 5. Regresión M55A

- [x] 5.1 Actualizar los nombres en `M55A-19-preparar-baseline.sql`, `M55A-Ronda3` y `M55A-Ronda4`; verificar que no se elimina ninguna comprobación.
- [x] 5.2 Repetir M55A-01 a M55A-15 en bases auxiliares; verificar PASS por caso.
- [x] 5.3 Repetir M55A-16 a M55A-18 con `MetadatosFirebirdTests`, `MIG_TEST_FIXTURE_DIR` y `MIG_M55A17_DATABASE` apuntando a fixtures nuevas; verificar que los 25 hashes no cambian. Sin fixtures, informar las 12 pruebas como bloqueadas.
- [x] 5.4 Repetir M55A-19 a M55A-30 en un juego auxiliar con nombres `MIG_*` fuera de `database/`; verificar 12/12 e informar la ruta usada.
- [x] 5.5 Repetir `M55A-Concurrencia` en una base `AUX_*` nueva, sin otras suites en curso; verificar 90/90.

## 6. Diagnóstico SignalR

- [x] 6.1 Registrar en `AgentSignalRIntegrationTests` tiempos monotónicos por fase, cada solicitud de token, los intervalos entre intentos y los cambios de conexión, sin tokens ni ConnectionId y sin modificar el Agent; verificar que una corrida fallida muestra la última fase y todos los intentos.
- [x] 6.2 Con la solución ya compilada, ejecutar la prueba aislada al menos 20 veces y la suite API al menos 10, **un proceso por vez** y sin otras cargas, con un TRX y la carga de CPU por corrida; verificar que cada falla queda asociada a una línea y a sus tiempos.
- [x] 6.3 Aplicar el criterio de confirmación de D6 y registrar en el informe los tiempos de cada intento, cantidad de corridas, fallas, distribución y conclusión. Si no se cumplen los tres puntos, dejar pendientes 7.1 a 7.3 y declarar los límites del diagnóstico.

## 7. Corrección SignalR (aprobada; sólo si 6.3 confirma la causa)

- [x] 7.1 Agregar una prueba determinista de la secuencia de esperas con la función de espera inyectada; verificar que falla con el código actual por la acumulación.
- [x] 7.2 Reiniciar la espera en `AgentHubConnectionService.RunAsync` tras una conexión establecida; verificar que pasa 7.1, que los fallos consecutivos siguen creciendo hasta el máximo y que reemplazo y rechazo siguen siendo terminales.
- [x] 7.3 Repetir 20 corridas aisladas y 10 de la suite API en las mismas condiciones de 6.2, registrando los tiempos; verificar cero fallas, el mismo plazo de 30 s, reconexión entre 12 y 18 s más el tiempo de conexión, y que se conservan las aserciones de autenticación, presencia, ping, reemplazo, revocación y desconexión.

## 8. Cierre

- [x] 8.1 Ejecutar las suites API y Agent completas, una después de la otra; verificar el resultado y separar las pruebas realmente ejecutadas de las 13 que terminan sin comprobar nada cuando faltan fixtures o conexión.
- [x] 8.2 Ejecutar `scripts/migraciones/Test-MigracionesE2E.ps1` si se modificó el Agent; verificar E05 y E06, o informarla como bloqueada si falta el certificado de desarrollo.
- [x] 8.3 Crear `validacion-integral/informe-fechas-y-signalr.md` con entorno, bases usadas, resultados, SHA-256 de los scripts, limitaciones, H08 abierto y condiciones previas al uso con datos reales; verificar que `informe-revalidacion.md` no cambia.
- [x] 8.4 Ejecutar `openspec validate migraciones-corregir-fechas-utc-y-diagnosticar-signalr --strict`; verificar que termina sin errores.

## Seguimiento del workflow

- Solicitar autorización expresa para recrear `MIG_REPOSITORIO`, `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B`; no forma parte de este change.
- No archivar hasta recibir la aprobación expresa del solicitante.
