# Diseño

## Contexto

Véase [proposal.md](proposal.md). El commit bajo prueba será fijado antes de cada ronda. La revisión de Fase 0 identificó el motor central en `database/migraciones/repository/`, el cliente en `database/migraciones/client/`, fixtures y suites preexistentes en `database/migraciones/tests/`, y evidencia histórica en `ejecucion.md` y `resultados-metadatos.md`.

La evidencia existente no sustituye las pruebas integrales: documenta instalaciones descartables, auditoría básica, bloqueo secuencial y 25 hashes CM1 iguales en tres fixtures. No demuestra aún concurrencia solapada, desconexión, todos los contratos central-cliente ni H01–H06.

## Objetivos / no objetivos

**Objetivos:**

- Ejecutar 30 casos deterministas contra Firebird 3 real sobre las cuatro bases de prueba autorizadas, aisladas de bases operativas ajenas.
- Separar evidencia previa, evidencia de esta etapa, pendientes y bloqueos; conservar comandos, versión, aislamiento, WAIT/NO WAIT y resultados observados sin secretos.
- Emitir GO sólo tras evidencia suficiente de todos los casos críticos, o NO-GO ante un defecto crítico/alto o una prueba crítica pendiente/bloqueada.

**No objetivos:**

- No modificar API, Agent, SignalR, publicación, ejecutor, baseline funcional ni reconciliación. La única excepción en motores SQL es retirar el charset explícito de textos generales para corregir H07.
- No usar bases distintas de `MIG_REPOSITORIO`, `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B`, ni registrar credenciales, backups o binarios. La eliminación, sobrescritura o recreación completa de estas FDB requiere autorización expresa.

## Decisiones

### D1. Aislamiento y preparación

Las rondas usarán exclusivamente las bases de prueba `MIG_REPOSITORIO`, `MIG_DEV`, `MIG_PROD_A` y `MIG_PROD_B`. Antes de ejecutarlas se verifican por MCP e `isql` la versión Firebird, dialecto, charset, alias y ruta física, y usuario efectivo, sin registrar credenciales. Los helpers rechazarán cualquier destino fuera de esa lista y de `database/`. Bases auxiliares descartables sólo se crearán cuando la instalación desde cero o una operación incompatible con el estado existente lo requiera.

La instalación central y las pruebas cliente se realizan sobre las bases autorizadas conforme a la ronda. Se permiten DML, DDL, transacciones, rollback, bloqueos, recuperaciones y objetos de prueba necesarios; la limpieza revierte sólo objetos de prueba. Nunca se elimina, sobrescribe ni recrea una FDB autorizada sin aprobación expresa.

### D6. Charset de almacenamiento y corrección H07

Los dominios, columnas, parámetros, variables PSQL y BLOB de texto de propósito general de ambos motores no declararán `CHARACTER SET UTF8` ni `ISO8859_1`: heredarán el charset predeterminado de la base. Se conservan `CHARACTER SET ASCII` para hash SHA-256, UUID y códigos técnicos. `SET NAMES UTF8`, la codificación de archivos y `Encoding.UTF8` de CM1/SHA-256 son contratos de conexión/canonicalización y no se modifican.

H07 se produjo en `MIG_DEV` (Firebird 3, página 4096, charset predeterminado ISO8859_1) al crear `UQ_DB_MIG_NOMBRE_SCRIPT`: `DM_MIG_TEXTO_255 CHARACTER SET UTF8` reserva hasta 1020 bytes y excede el límite de clave. Con el dominio heredado de ISO8859_1 la clave ocupa como máximo 255 bytes. No se reducen longitudes ni restricciones. La base quedó parcialmente instalada; su recreación o limpieza integral requiere autorización expresa antes de reintentar.

### D2. Ejecución reproducible y evidencia

Los artefactos de prueba vivirán en `database/migraciones/tests/validacion-integral/`, separados de los motores. MCP se usará para preflight, inspección y diagnóstico; `isql` para scripts reproducibles y .NET para conexiones/transacciones independientes y concurrencia. Cada caso tendrá precondiciones, datos, pasos, aserciones positivas/negativas, comprobación posterior desde conexión/transacción independiente y limpieza. `SET BAIL ON` se empleará para suites positivas.

La evidencia mínima es: commit, hash de los scripts usados, Firebird/isql, dialecto/charset, configuración transaccional, salida sanitizada, consultas de verificación y estado final. La matriz es el índice de evidencia; `resultados.md` sólo podrá elevar un caso a `PASS` con enlaces o referencias verificables.

### D3. Concurrencia y transacciones

M55A-19 y M55A-23 usarán dos procesos/conexiones independientes coordinados con una barrera externa, de manera que ambas transacciones alcancen el intento de adquisición/recuperación antes de liberar la primera. Se registrarán aislamiento, `WAIT`/`NO WAIT` y timeout. Una serialización donde la primera confirme antes del intento rival es inválida para esos casos.

Los casos de rollback comprobarán metadatos, historial y hashes desde una conexión nueva. Se probará `AUTODDL`, commits implícitos/efectivos, rollback y `SET BAIL` de `isql` mediante fixtures; no se asumirá atomicidad a partir del `COMMIT` final del instalador.

### D4. Baseline, metadatos y contratos

CM1 reutiliza como `PASS PREVIO` la comparación documentada de 25 hashes, sin repetirla completa salvo regresión. Los casos nuevos se concentran en divergencia, clasificación y preservación de `HASH_LOCAL`. Cuando la inicialización de baseline o persistencia de `HASH_ACTUAL` sea necesaria, se simulará en fixture SQL explícita y se etiquetará como validación de capacidad, nunca como certificación de funcionalidad aún no implementada.

La ronda contractual simula registros coherentes en bases aisladas, incluida ALTA/MODIFICACION/BAJA, pero no implementa ni certifica publicación, ejecución o consolidación distribuida.

### D5. Hallazgos y decisión

H01–H06 se tratan como hipótesis. Un hallazgo incluye ubicación, requisito, reproducción mínima, esperado/observado, severidad, impacto GO/NO-GO y propuesta. Si aparece defecto crítico, se detienen los casos dependientes y se solicita autorización antes de tocar código productivo.

No se emite GO parcial: hasta concluir rondas 1–4 la evaluación es `NO DECIDIDO`. Un `NO-GO` anticipado puede emitirse si se confirma un criterio fatal; no autoriza correcciones automáticas.

## Riesgos / compensaciones

- [Alias/ruta no pertenecen a una de las cuatro bases autorizadas, o las herramientas no están disponibles] → marcar el caso `BLOCKED`, documentar el requisito faltante y no sustituirlo por una simulación.
- [Versionado de `.fdb` o credenciales hallados fuera de estos artefactos] → no alterarlos en esta etapa; registrarlo como riesgo de higiene y evitar exponer secretos.
- [DDL de Firebird con commits o bloqueo distinto al supuesto] → medirlo en fixture y basar la decisión en el comportamiento observado.
- [La concurrencia sea difícil de reproducir con `isql`] → usar un helper de prueba con barrera, nunca una ejecución secuencial como sustituto.
- [Simulación contractual se interprete como funcionalidad] → marcar expresamente su límite en matriz y resultados.

## Plan de ejecución y reversión

1. Fase 0: revisar, crear y validar estos artefactos; detenerse.
2. Con autorización por ronda, verificar identidad de las bases autorizadas, ejecutar sólo la ronda autorizada, actualizar matriz/resultados/hallazgos y detenerse.
3. Ante error, conservar salida y estado, revertir sólo objetos de prueba; solicitar autorización antes de eliminar, sobrescribir o recrear una FDB, y no cambiar motores.
4. Tras Ronda 4, elaborar informe consolidado y esperar aprobación antes de archivar.
