# Tareas

## 1. Aprobaciones previas de modelo

- [ ] 1.1 Aprobar el ciclo de estado de `DB_SCRIPTS_MIGRACIONES`, el formato de identidad autenticada de la API y la retención de auditoría; verificar que la decisión actualice `design.md` y el contrato de publicación antes de crear SQL.
- [ ] 1.2 Aprobar el nombre, columnas, tabla hija de auditorías y semántica idempotente de `DB_PUBLICACIONES_MIGRACIONES`; verificar un diagrama relacional actualizado y una revisión que demuestre que no representa staging.
- [ ] 1.3 Confirmar en una instancia Firebird descartable la versión, charset e isolation efectivos del destino; verificar `SELECT rdb$get_context('SYSTEM', 'ENGINE_VERSION')`, Dialect 3 y las capacidades requeridas para identity, BLOB y bloqueo concurrente.

## 2. Scripts autónomos del repositorio

- [ ] 2.1 Crear `database/migraciones/README.md` y `database/migraciones/repository/install.sql` con el orden de instalación aprobado y la advertencia de no ejecución automática; verificar la secuencia documentada en una base nueva descartable.
- [ ] 2.2 Implementar `domains.sql` con equivalentes autónomos de `T_CLAVE_UNICA`, `T_BOOLEAN` y `T_FECHA`, y las excepciones propias; verificar que no haya referencias a dominios, generadores ni excepciones JK3 mediante `rg`.
- [ ] 2.3 Implementar `schema.sql` con las diez tablas adaptadas, `DB_PUBLICACIONES_MIGRACIONES` y sus auditorías, PK/FK, CHECK, UNIQUE e índices del diseño; verificar el catálogo resultante contra la matriz de D2 y que no exista ninguna tabla `DB_SEMI_*`, usuarios, roles, clasificación ni prerequisitos.
- [ ] 2.4 Implementar `seed.sql` con la configuración obligatoria y DEV, PROD_A y PROD_B sin datos de conexión; verificar que su ejecución no inserte credenciales, usuarios, roles, empresas ni datos históricos JK3.
- [ ] 2.5 Crear `procedures.sql` vacío o sólo con los procedimientos posteriormente aprobados y justificados; verificar que no contenga llamadas `SPDB_*` heredadas, `SET_SCRIPTS*`, `UDP_SCRIPTS_SQL`, `PROC_INS_*` ni `EJECUTAR_*` externos.

## 3. Integridad y contratos de publicación

- [ ] 3.1 Implementar las restricciones que garanticen hash oficial único, sentencia ordenada única por script, versión única por objeto cliente e historial único entorno-script; verificar cada violación con pruebas SQL negativas en una base descartable.
- [ ] 3.2 Implementar el acceso .NET futuro dentro de una transacción explícita de `ElPrado.Migraciones.Api`, sin mantenerla durante SignalR; verificar rollback íntegro al forzar una falla entre cabecera, detalles, hashes, resoluciones y operación durable.
- [ ] 3.3 Implementar y probar la revalidación final de todos los hashes afectados con dos conexiones Firebird concurrentes; verificar que un cambio intermedio aborta la publicación sin dejar filas parciales.
- [ ] 3.4 Implementar la correlación durable de publicación/consolidación y los identificadores de auditorías locales; verificar reintentos idempotentes después de una desconexión simulada entre confirmación central y registro local, sin crear un segundo script.

## 4. Contratos para el motor cliente y administración

- [ ] 4.1 Implementar las consultas parametrizadas Dapper para catálogo de objetos cliente, versiones, reglas de exclusión, hashes, scripts y entorno; verificar aliases, cancelación, límites transaccionales y que API nunca recibe una cadena local del Agent.
- [ ] 4.2 Documentar el contrato central-cliente de IDs, tipo/nombre de objeto, hash, orden, auditoría, versión, reglas y `NOMBRE_CHANGE`; verificar que cada campo tenga origen y destino identificados sin introducir endpoints ni SignalR en esta etapa.
- [ ] 4.3 Implementar operaciones administrativas de entornos, cambios pendientes y reglas de exclusión sin usuarios SQL heredados; verificar que la autoría deriva de la identidad API autenticada y que una divergencia no aplica una corrección automática.

## 5. Verificación de instalación y no regresión

- [ ] 5.1 Agregar pruebas de integración descartables que ejecuten la instalación completa y validen dominios, esquema, semillas, ausencia de dependencias JK3 e idempotencia de los scripts permitidos; verificar ejecución contra la versión Firebird confirmada.
- [ ] 5.2 Revisar incrementalmente `database/migraciones/repository/changes/` para que no existan scripts destructivos contra producción; verificar que el plan de rollback no use `DROP` automático ni modifique bases existentes sin change aprobado.
- [ ] 5.3 Ejecutar `openspec validate migraciones-motor-sql-repositorio --strict`, pruebas de integración del motor y las pruebas de API/Agent en alcance; registrar resultados y bloqueos reales en el change.

## Workflow follow-up

- Solicitar revisión de las decisiones de diseño pendientes antes de iniciar la implementación.
- Aplicar y archivar el change sólo mediante los flujos OpenSpec correspondientes tras completar las tareas.
