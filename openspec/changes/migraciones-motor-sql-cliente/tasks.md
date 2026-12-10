# Tareas

## 1. Cerrar decisiones verificables del diseño

- [x] 1.1 Relevar el contrato de `DB_VERSIONES_OBJETOS` con los catálogos centrales y conservarlo separado del historial de negocio; verificar identidad por tipo y nombre y versión exclusivamente local de objetos internos, sin inferir equivalencia ni sincronización central.
  - Verificado contra `database/migraciones/repository/schema.sql`: las publicaciones centrales se identifican por operación/script y auditoría de origen; no tienen versión equivalente para objetos internos. `DB_VERSIONES_OBJETOS` cliente usa `UNIQUE (TIPO_OBJETO, NOMBRE_OBJETO)` y `VERSION_OBJETO` exclusivamente local, sin FK ni sincronización central.
- [x] 1.2 Ejecutar casos DDL para constraints, índices, secuencias y `RECREATE`, registrar los eventos reales de `DDL_TRIGGER` y cerrar la cobertura del trigger; verificar los resultados con consultas a auditoría.
  - Firebird 3.0 sobre fixture ISO8859_1 descartable: `ALTER TABLE ... ADD CONSTRAINT` emitió `ALTER TABLE`; un índice y una secuencia emitieron `CREATE INDEX` y `CREATE SEQUENCE`; `RECREATE PROCEDURE` emitió `DROP PROCEDURE` y `CREATE PROCEDURE`. Las siete filas quedaron en `DB_AUDITORIA_CAMBIOS`; un DDL seguido de `ROLLBACK` no dejó auditoría.
La tarea anterior 1.3 de canonicalización y comparación de fixtures se traslada a `migraciones-metadatos-estructurales` (preparación, tareas por tipo y 10.1–10.3); permanece pendiente allí, sin marcarla terminada aquí.

## 2. Instalar el modelo SQL cliente

- [x] 2.1 Crear `database/migraciones/client/install.sql`, dominios y excepciones compatibles con Firebird 3/Dialect 3; verificar instalación desde `isql` en una fixture descartable ISO8859_1.
  - Instalación existente ejecutada con `isql -b` sobre una fixture nueva ISO8859_1 con baseline, en Firebird 3.0.10: sin errores; `DDL_AUDITAR_DB` activo y baseline `PENDIENTE`.
- [ ] 2.2 Implementar `schema.sql` con las tablas conservadas, FKs internas, claves, restricciones e índices del diseño; verificar ausencia de `DB_SEMI_*`, usuarios, roles, prerrequisitos y referencias JK3.
- [x] 2.3 Implementar `seed.sql` y configuración singleton de entorno/baseline sin rutas ni credenciales; verificar que DEV, PROD_A y PROD_B se representen sin datos de conexión.
  - En Firebird 3.0.10 la semilla dejó DEV/PENDIENTE; se cambiaron a PROD_A y PROD_B en una transacción y un rollback devolvió DEV. La tabla de configuración no contiene rutas ni credenciales.
- [ ] 2.4 Documentar instalación con auditoría activa y baseline pendiente, bajo ventana de mantenimiento; verificar que instalar no modifique objetos ni datos de negocio.

## 3. Implementar auditoría, bloqueo e historial local

- [ ] 3.1 Implementar procedimientos mínimos de lectura del motor, contextos y bloqueo sin autenticación ni orquestación; verificar adquisición concurrente desde dos conexiones y recuperación explícita sin TTL. La extracción y canonicalización pertenecen exclusivamente a `migraciones-metadatos-estructurales`.
- [ ] 3.2 Implementar `DDL_AUDITAR_DB` y reglas de exclusión locales; verificar CREATE, ALTER, DROP, `OPENSPEC_CHANGE`, exclusiones, migración controlada y rollback de DDL.
- [ ] 3.3 Implementar estructuras y restricciones de historial, objetos, omisiones y claves idempotentes; verificar integridad y unicidad mediante SQL sin implementar consolidación funcional.
- [x] 3.4 Documentar el contrato operativo de sesiones dedicadas y limpieza de `EN_MIGRACION`/`OPENSPEC_CHANGE`; verificar que una conexión reutilizada no conserva contexto.
  - En Firebird 3.0.10, ambos contextos quedaron `NULL` al ejecutar `SPDB_DESACTIVAR_EN_MIGRACION` y consultarlos en la misma conexión. Contrato en `database/migraciones/client/sesiones.md`.

## 4. Verificar compatibilidad e integridad

- [ ] 4.1 Crear suite SQL descartable bajo `database/migraciones/tests/` para instalación, preservación de baseline, ausencia JK3/staging e integridad referencial; verificar ejecución completa con `isql` y `SET BAIL ON`.
La tarea anterior 4.2 de pruebas SHA-256 por tipo, saltos de línea y secuencias se traslada a `migraciones-metadatos-estructurales` (secciones 1–10); permanece pendiente allí.
- [ ] 4.3 Verificar en dos transacciones la adquisición confirmada del bloqueo y el rollback del DDL e historial, comprobando que el bloqueo persiste; registrar versión exacta de Firebird y resultados reales.
- [ ] 4.4 Comparar los contratos producidos con `DB_PUBLICACIONES_MIGRACIONES` y `DB_PUBLICACIONES_AUDITORIAS` sin editar el motor central; documentar y abrir un change separado para cualquier incompatibilidad.

## Workflow follow-up

- Integración entregada por `migraciones-metadatos-estructurales`: Firebird
  3.0.10 compiló ambos procedimientos en el instalador cliente; la fixture
  conservó baseline pendiente y auditoría activa. La comprobación comparativa
  de baseline y las suites `isql -b` se registran en
  `database/migraciones/tests/ejecucion.md`. El inventario distingue objetos
  excluidos/no soportados y rechaza constraints de nombre ambiguo; consultar
  `database/migraciones/client/canonicalizacion.md` antes de consumir hashes.
- Completar y verificar `migraciones-metadatos-estructurales` antes de retomar este change; consume su integración y resultados sin reimplementar ni duplicar sus scripts.
- Servicio de hashes y baseline funcional, ejecutor, publicación, consolidación, reconciliación y SignalR quedan para changes posteriores. Las pruebas de SHA-256 podrán usar herramientas auxiliares sin servicios funcionales.
- Definir en un change central separado el contrato y la sincronización de versiones de objetos internos antes de implementar esa integración; los catálogos centrales actuales no tienen versión equivalente.
- Ejecutar revisión técnica de las decisiones pendientes antes de aplicar el change.
- Archivar el change sólo después de implementar y verificar las tareas aprobadas.
