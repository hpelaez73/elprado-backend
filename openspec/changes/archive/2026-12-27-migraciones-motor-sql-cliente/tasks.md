# Tareas

## 1. Cerrar decisiones verificables del diseño

- [x] 1.1 Relevar el contrato de `DB_VERSIONES_OBJETOS` con los catálogos centrales y conservarlo separado del historial de negocio; verificar identidad por tipo y nombre y versión exclusivamente local de objetos internos, sin inferir equivalencia ni sincronización central.
  - Verificado contra `database/migraciones/repository/schema.sql`: las publicaciones centrales se identifican por operación/script y auditoría de origen; no tienen versión equivalente para objetos internos. `DB_VERSIONES_OBJETOS` cliente usa `UNIQUE (TIPO_OBJETO, NOMBRE_OBJETO)` y `VERSION_OBJETO` exclusivamente local, sin FK ni sincronización central.
- [x] 1.2 Ejecutar casos DDL para constraints, índices, secuencias y `RECREATE`, registrar los eventos reales de `DDL_TRIGGER` y cerrar la cobertura del trigger; verificar los resultados con consultas a auditoría.
  - Firebird 3.0 sobre fixture ISO8859_1 descartable: `ALTER TABLE ... ADD CONSTRAINT` emitió `ALTER TABLE`; un índice y una secuencia emitieron `CREATE INDEX` y `CREATE SEQUENCE`; `RECREATE PROCEDURE` emitió `DROP PROCEDURE` y `CREATE PROCEDURE`. Las siete filas quedaron en `DB_AUDITORIA_CAMBIOS`; un DDL seguido de `ROLLBACK` no dejó auditoría.
La tarea anterior 1.3 de canonicalización y comparación de fixtures fue trasladada a `migraciones-metadatos-estructurales` (preparación, tareas por tipo y 10.1–10.3). Su dependencia quedó satisfecha: las 18 tareas se validaron y el change fue archivado el 9 de diciembre de 2026; este motor consume CM1 sin duplicarla.

## 2. Instalar el modelo SQL cliente

- [x] 2.1 Crear `database/migraciones/client/install.sql`, dominios y excepciones compatibles con Firebird 3/Dialect 3; verificar instalación desde `isql` en una fixture descartable ISO8859_1.
  - Instalación existente ejecutada con `isql -b` sobre una fixture nueva ISO8859_1 con baseline, en Firebird 3.0.10: sin errores; `DDL_AUDITAR_DB` activo y baseline `PENDIENTE`.
- [x] 2.2 Implementar `schema.sql` con las tablas conservadas, FKs internas, claves, restricciones e índices del diseño; verificar ausencia de `DB_SEMI_*`, usuarios, roles, prerrequisitos y referencias JK3.
  - `database/migraciones/client/schema.sql` contiene exclusivamente las tablas locales del diseño, FKs hijas hacia `DB_MIGRACIONES`, claves de idempotencia y los índices por objeto/auditoría. La inspección estática no encontró `DB_SEMI_*`, `DB_USUARIOS`, `DB_ROLES_USUARIOS`, `DB_PREREQUISITOS_LOC` ni referencias JK3; `tests/client-suite.sql` deja la misma condición como aserción ejecutable.
  - Firebird 3.0.10: instalación y suite cliente ejecutadas correctamente en fixture ISO8859_1 descartable después de abreviar identificadores de restricciones a 31 caracteres.
- [x] 2.3 Implementar `seed.sql` y configuración singleton de entorno/baseline sin rutas ni credenciales; verificar que DEV, PROD_A y PROD_B se representen sin datos de conexión.
  - En Firebird 3.0.10 la semilla dejó DEV/PENDIENTE; se cambiaron a PROD_A y PROD_B en una transacción y un rollback devolvió DEV. La tabla de configuración no contiene rutas ni credenciales.
- [x] 2.4 Documentar instalación con auditoría activa y baseline pendiente, bajo ventana de mantenimiento; verificar que instalar no modifique objetos ni datos de negocio.
  - `database/migraciones/client/README.md` documenta el procedimiento, sus límites y la verificación descartable. El instalador sólo incluye scripts del motor; la suite cliente compara los datos de negocio de la fixture y exige trigger activo y baseline `PENDIENTE`.

## 3. Implementar auditoría, bloqueo e historial local

- [x] 3.5 Implementar historial durable inmutable de adquisición, liberación y recuperación; restringir recuperación, validar identidad y evidencia y verificar atomicidad, concurrencia y privilegios en Firebird 3. La comprobación funcional de inactividad y la autorización corresponden al futuro ejecutor.
  - `DB_HISTORIAL_BLOQUEOS` registra en la misma transacción adquisición, liberación y recuperación; su trigger rechaza `UPDATE` y `DELETE`. La recuperación exige ambas identidades, propietario, autor, motivo y evidencia no vacíos, y `PUBLIC` no tiene ejecución del procedimiento. Firebird 3.0.10 verificó el rechazo atómico sin evidencia y una única recuperación durable; la inactividad y autorización siguen a cargo del ejecutor futuro.

- [x] 3.1 Implementar procedimientos mínimos de lectura del motor, contextos y bloqueo sin autenticación ni orquestación; verificar adquisición concurrente desde dos conexiones y recuperación explícita sin TTL. La extracción y canonicalización pertenecen exclusivamente a `migraciones-metadatos-estructurales`.
  - Firebird 3.0.10: la primera conexión confirmó `SPDB_ADQUIRIR_BLOQUEO_DEPLOY`, la segunda recibió `EX_MIG_BLOQUEO_ACTIVO` y la recuperación explícita no aplicó TTL.
- [x] 3.2 Implementar `DDL_AUDITAR_DB` y reglas de exclusión locales; verificar CREATE, ALTER, DROP, `OPENSPEC_CHANGE`, exclusiones, migración controlada y rollback de DDL.
  - `client-suite.sql` verificó en Firebird 3.0.10 las tres auditorías de un CREATE/ALTER/DROP etiquetado, exclusión, sesión `EN_MIGRACION` y rollback sin evidencia durable.
- [x] 3.3 Implementar estructuras y restricciones de historial, objetos, omisiones y claves idempotentes; verificar integridad y unicidad mediante SQL sin implementar consolidación funcional.
  - La suite descartable verificó FKs, forma de hashes por tipo de cambio, unicidades por operación/script/auditoría/objeto y la ausencia de consolidación funcional.
- [x] 3.4 Documentar el contrato operativo de sesiones dedicadas y limpieza de `EN_MIGRACION`/`OPENSPEC_CHANGE`; verificar que una conexión reutilizada no conserva contexto.
  - En Firebird 3.0.10, ambos contextos quedaron `NULL` al ejecutar `SPDB_DESACTIVAR_EN_MIGRACION` y consultarlos en la misma conexión. Contrato en `database/migraciones/client/sesiones.md`.

## 4. Verificar compatibilidad e integridad

- [x] 4.1 Crear suite SQL descartable bajo `database/migraciones/tests/` para instalación, preservación de baseline, ausencia JK3/staging e integridad referencial; verificar ejecución completa con `isql` y `SET BAIL ON`.
  - `client-suite.sql` se ejecutó con `isql -b -ch UTF8` en Firebird 3.0.10 sobre fixture ISO8859_1 nueva, con `SET BAIL ON`, sin errores.
La tarea anterior 4.2 de pruebas SHA-256 por tipo, saltos de línea y secuencias fue trasladada a `migraciones-metadatos-estructurales` (secciones 1–10). Su dependencia quedó satisfecha mediante el change archivado y sus especificaciones vigentes; no se reimplementa en este motor.
- [x] 4.3 Verificar en dos transacciones la adquisición confirmada del bloqueo y el rollback del DDL e historial, comprobando que el bloqueo persiste; registrar versión exacta de Firebird y resultados reales.
  - Firebird `WI-V3.0.10.33601`: dos conexiones `isql` confirmaron una adquisición y rechazaron la segunda; `client-rollback-transaccion.sql` revirtió DDL, auditoría e historial sin liberar el bloqueo confirmado. Resultados en `database/migraciones/tests/ejecucion.md`.
- [x] 4.4 Comparar los contratos producidos con `DB_PUBLICACIONES_MIGRACIONES` y `DB_PUBLICACIONES_AUDITORIAS` sin editar el motor central; documentar y abrir un change separado para cualquier incompatibilidad.
  - Comparación documentada en `database/migraciones/client/contrato-central.md` contra `database/migraciones/repository/schema.sql`. Las identidades de operación/script, auditorías exactas y transición de consolidación son compatibles; no se detectó incompatibilidad que requiera un change central.

## Workflow follow-up

- Integración entregada por `migraciones-metadatos-estructurales`: Firebird
  3.0.10 compiló ambos procedimientos en el instalador cliente; la fixture
  conservó baseline pendiente y auditoría activa. La comprobación comparativa
  de baseline y las suites `isql -b` se registran en
  `database/migraciones/tests/ejecucion.md`. El inventario distingue objetos
  excluidos/no soportados y rechaza constraints de nombre ambiguo; consultar
  `database/migraciones/client/canonicalizacion.md` antes de consumir hashes.
- Dependencia satisfecha: `migraciones-metadatos-estructurales` fue validado estrictamente y archivado el 9 de diciembre de 2026. Este change consume su integración y resultados sin reimplementar ni duplicar sus scripts.
- Servicio de hashes y baseline funcional, ejecutor, publicación, consolidación, reconciliación y SignalR quedan para changes posteriores. Las pruebas de SHA-256 podrán usar herramientas auxiliares sin servicios funcionales.
- Definir en un change central separado el contrato y la sincronización de versiones de objetos internos antes de implementar esa integración; los catálogos centrales actuales no tienen versión equivalente.
- Ejecutar revisión técnica de las decisiones pendientes antes de aplicar el change.
- Archivar el change sólo después de implementar y verificar las tareas aprobadas.
