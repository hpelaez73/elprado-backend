# Tareas

## 1. Cerrar decisiones verificables del diseño

- [ ] 1.1 Ejecutar el relevamiento de catálogos en una base Firebird 3 descartable y decidir, con evidencia, si `DB_VERSIONES_OBJETOS` se conserva o se fusiona; verificar que no se pierda historial ni hash vigente.
- [ ] 1.2 Ejecutar casos DDL para constraints, índices, secuencias y `RECREATE`, registrar los eventos reales de `DDL_TRIGGER` y cerrar la cobertura del trigger; verificar los resultados con consultas a auditoría.
- [ ] 1.3 Publicar y aprobar `canonicalizacion.md` con serialización, orden, charset, LF, NULL/ausencia y cobertura de objetos; verificar hashes iguales sobre dos fixtures equivalentes.

## 2. Instalar el modelo SQL cliente

- [ ] 2.1 Crear `database/migraciones/client/install.sql`, dominios y excepciones compatibles con Firebird 3/Dialect 3; verificar instalación desde `isql` en una fixture descartable ISO8859_1.
- [ ] 2.2 Implementar `schema.sql` con las tablas conservadas, FKs internas, claves, restricciones e índices del diseño; verificar ausencia de `DB_SEMI_*`, usuarios, roles, prerrequisitos y referencias JK3.
- [ ] 2.3 Implementar `seed.sql` y configuración singleton de entorno/baseline sin rutas ni credenciales; verificar que DEV, PROD_A y PROD_B se representen sin datos de conexión.
- [ ] 2.4 Documentar y automatizar el orden seguro de baseline y activación de auditoría; verificar que instalar no modifique objetos ni datos de negocio de la fixture.

## 3. Implementar auditoría, bloqueo e historial local

- [ ] 3.1 Implementar procedimientos mínimos de lectura/canonicalización, contextos y bloqueo sin autenticación ni orquestación; verificar adquisición concurrente desde dos conexiones y recuperación explícita sin TTL.
- [ ] 3.2 Implementar `DDL_AUDITAR_DB` y reglas de exclusión locales; verificar CREATE, ALTER, DROP, `OPENSPEC_CHANGE`, exclusiones, migración controlada y rollback de DDL.
- [ ] 3.3 Implementar historial de migración, objetos, omisiones, hashes y consolidación local idempotente; verificar reintento de la misma `ID_OPERACION` sin repetir DDL.
- [ ] 3.4 Documentar el contrato operativo de sesiones dedicadas y limpieza de `EN_MIGRACION`/`OPENSPEC_CHANGE`; verificar que una conexión reutilizada no conserva contexto.

## 4. Verificar compatibilidad e integridad

- [ ] 4.1 Crear suite SQL descartable bajo `database/migraciones/tests/` para instalación, preservación de baseline, ausencia JK3/staging e integridad referencial; verificar ejecución completa con `isql` y `SET BAIL ON`.
- [ ] 4.2 Agregar pruebas de canonicalización SHA-256 para tablas, vistas, procedimientos, triggers, dominios, excepciones, índices y secuencias; verificar normalización de saltos de línea y exclusión del valor corriente de secuencia.
- [ ] 4.3 Validar atomicidad de DDL, hash, historial y bloqueo en una transacción Firebird 3 sin commits intermedios; verificar rollback integral ante falla inducida.
- [ ] 4.4 Comparar los contratos producidos con `DB_PUBLICACIONES_MIGRACIONES` y `DB_PUBLICACIONES_AUDITORIAS` sin editar el motor central; documentar y abrir un change separado para cualquier incompatibilidad.

## Workflow follow-up

- Ejecutar revisión técnica de las decisiones pendientes antes de aplicar el change.
- Archivar el change sólo después de implementar y verificar las tareas aprobadas.
