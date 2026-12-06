# Diseño

## Contexto

Ver [proposal.md](proposal.md). Se relevó FirebirdMigraciones en el commit `4e03c9608aeacb5ed8dee339f669fee54e343718`: `sql/migraciones-cliente.sql`, `migraciones-repositorio.sql`, `datos-iniciales.sql`, dominios, procedimientos y trigger DDL. Se contrastó con el motor central archivado, sus dominios `DM_HASH_SHA256` ASCII y tablas de publicación, y con las fixtures cliente ISO8859_1. No se conectó ni modificó MIG_REPOSITORIO, MIG_DEV, MIG_PROD_A o MIG_PROD_B.

El original usa `HASH()` sin algoritmo en `SPDB_CREAR_HASH_OBJETO`; Firebird 3 documenta `HASH(string)` con resultado `BIGINT`, no SHA-256. También conserva staging, autenticación, usuarios y prerrequisitos que contradicen las decisiones aprobadas.

## Objetivos / no objetivos

**Objetivos:**

- Diseñar scripts cliente autónomos, metadatos compatibles con Firebird 3 y pruebas reproducibles descartables.
- Conservar auditoría DDL, integridad, historial, exclusiones y bloqueo local sin dependencias del proceso .NET para el trigger.
- Definir la frontera que permitirá al futuro Agent aplicar DDL, calcular hashes y reconciliar publicaciones idempotentemente.

**No objetivos:**

- Crear scripts SQL, ejecutar pruebas sobre bases operativas, código C#, API, SignalR, publicación, selección/optimización, ejecutor o reconciliación.
- Alterar el motor central, su contrato SHA-256 o la arquitectura de proyectos.

## Decisiones

### D1. Organización, tipos e instalación

La implementación futura se alojará en `database/migraciones/client/`: `install.sql`, `domains.sql`, `exceptions.sql`, `schema.sql`, `procedures.sql`, `triggers.sql` y `seed.sql`; se justifica además `canonicalizacion.md` para fijar formato y cobertura de hashes. `install.sql` ejecutará, con `isql`, dominios → excepciones → esquema → procedimientos → triggers inactivos/activos → seed → `COMMIT`. Usará Dialect 3; textos de metadatos serán UTF8 y hashes/UUID ASCII, incluso cuando la base sea ISO8859_1.

La instalación crea primero las tablas y datos de configuración, realiza baseline inicial de hashes mediante el flujo documentado y sólo entonces activa `DDL_AUDITAR_DB`; sus propios DDL se excluyen por fase de activación, no por un bypass persistente. No almacena rutas ni credenciales; la identidad de entorno es DEV/PROD_A/PROD_B, sin conexión remota.

### D2. Modelo relacional propuesto y clasificación de tablas

| Tabla original | Decisión y justificación |
|---|---|
| `DB_MIGRACIONES` | Conservar simplificada: PK identity, operación/script oficial, fecha UTC, identificador de operación, origen y consolidación; elimina FK/columna de usuario. |
| `DB_MIGRACIONES_OBJETOS` | Conservar: hija FK de migración, PK identity y `UNIQUE(migración,tipo,nombre)`; guarda tipo de cambio, hash previo/resultante y orden. |
| `DB_MIGRACIONES_OMITIDOS` | Conservar: hija FK de migración; `UNIQUE(migración,tipo,nombre)` y referencia lógica al script posterior. |
| `DB_BLOQUEO_DEPLOY` | Rediseñar: una sola fila con PK constante, `ID_OPERACION` ASCII único, propietario técnico/fecha y estado diagnóstico; sin FK a usuarios ni TTL liberador. |
| `DB_AUDITORIA_CAMBIOS` | Conservar: identity nativa, evento/tipo/nombre, SQL BLOB UTF8, fecha, `CURRENT_USER` y contexto SYSTEM; `NOMBRE_CHANGE` opcional; sin `COD_USUARIO_DB`. Índices para pendientes/objeto. |
| `DB_HASHES_OBJETOS` | Conservar: `UNIQUE(tipo,nombre)`, SHA-256 ASCII, versión/cobertura canónica y fecha. Ausencia representa baja/inexistencia. |
| `DB_VERSIONES_OBJETOS` | Simplificar o fusionar con historial de migración tras confirmar que no duplica hashes e historial; ninguna tabla física adicional se aprobará sin esa demostración. |
| `DB_CONFIGURACIONES` | Conservar con PK singleton: entorno y versión de baseline, sin usuario/credencial. |
| `DB_REGLAS_EXCLUSION` | Conservar local y directa, con PK identity, tipo/nombre o patrón justificado, activo y descripción; sin réplica/staging. |
| `DB_OBJETOS_DESCARTADOS` | Conservar sólo si se diferencia de una exclusión local permanente; de hacerlo, PK `(tipo,nombre)` y sin usuario. Si no, fusionar justificadamente con reglas. |
| `DB_SEMI_*`, `DB_USUARIOS`, `DB_ROLES_USUARIOS`, `DB_PREREQUISITOS_LOC` | Eliminar: staging, autenticación, autorización, sincronización y prerrequisitos quedan fuera del diseño. |

Las FKs son únicamente internas: detalles y omisiones hacia migración. No habrá FK a repositorio, usuarios, bases remotas ni archivos. Los índices finales cubrirán búsqueda por operación, auditorías pendientes y `(tipo,nombre)`; se precisarán en implementación con pruebas de plan/volumen.

### D3. Procedimientos originales

| Clasificación | Procedimientos |
|---|---|
| Conservar/simplificar | `SPDB_CREAR_HASH_OBJETO` (sólo extracción canónica), `SPDB_EXISTE_OBJETO_DB`, `SPDB_ESTADO_BLOQUEO_DEPLOY`, `SPDB_LIBERAR_BLOQUEO_DEPLOY`, activar/desactivar `EN_MIGRACION` si su interfaz sigue siendo necesaria. |
| Trasladar a .NET | `SPDB_INICIAR_MIGRACION`, `SPDB_FINALIZAR_MIGRACION`, `SPDB_REGISTRAR_MIGRACION_LOCAL`, `SPDB_OPTIMIZAR_CAMBIOS_LOC`, `SPDB_LISTAR_CAMBIOS_PENDIENTES`, armado/listado de selecciones, notificaciones y resumen. |
| Eliminar | login, usuarios/roles, todos los `CARGAR_SEMI_*`, diferencias/sincronizaciones, selección/cancelación, prerequisitos, configuración de usuario y notificación basada en eventos. |
| Requiere análisis adicional | `SPDB_SPLIT_OBJETOS_DB`, `SPDB_MARCAR_VERSION_OBJETO`, descarte, configuración de entorno y tipos DDL: se decidirán sólo al cerrar el modelo final y casos de interoperabilidad. |

La adquisición atómica del bloqueo se realizará desde .NET con una transacción y una inserción/actualización protegida por la PK única; Firebird aporta el conflicto de escritura. El registro persistente no sustituye el bloqueo transaccional. La recuperación exige confirmar que el poseedor no está activo y dejar evidencia; no hay expiración automática para migraciones largas.

### D4. Trigger DDL y sesiones

`DDL_AUDITAR_DB` será un trigger `BEFORE/AFTER ANY DDL STATEMENT` evaluado con ambos momentos: BEFORE conserva texto/evento y permite veto; AFTER es el único punto para observar metadatos resultantes. Se usará la combinación mínima necesaria y el mismo límite transaccional; auditoría e información de migración se revierten con el DDL. Se registran `CREATE`, `ALTER`, `DROP`, `CREATE OR ALTER`, `RECREATE`, dominios, constraints, índices y secuencias según el namespace `DDL_TRIGGER`; `RECREATE` puede generar DROP y CREATE, por lo que cada evento debe conservarse como auditoría separada.

No se utilizará transacción autónoma: preservaría intentos fallidos y rompería el requisito de rollback. El trigger no será la única fuente durable de cambios: el futuro ejecutor graba historial y hashes en la misma transacción de negocio. El `POST_EVENT` original queda fuera; un consumidor futuro no depende de él.

Sólo `USER_SESSION.EN_MIGRACION` y `USER_SESSION.OPENSPEC_CHANGE` sobreviven. El ejecutor los establece y limpia con `finally` en sesión dedicada sin pooling; rollback a savepoint no restaura contextos, por lo que limpiar es obligatorio antes de reutilizar conexión. Son etiquetas de flujo, nunca autorización.

### D5. Hashes: alternativas y recomendación

| Alternativa | Resultado |
|---|---|
| A. SHA-256 en Firebird 3 sin dependencias | No viable: la referencia Firebird 3 sólo define `HASH(string)` como `BIGINT`; el algoritmo original no cumple `CHAR(64)` SHA-256. No se añadirán UDFs. |
| B. Canonizar en Firebird y SHA-256 en .NET | Recomendada: consulta determinista de catálogos, orden y normalización definidos; Agent calcula bytes UTF8 y SHA-256 hexadecimal minúsculo. Conserva contrato central sin dependencia nativa. |
| C. Conservar algoritmo original/adaptar central | Rechazada: cambia silenciosamente un contrato central archivado y no asegura 64 hexadecimales; sólo sería posible con change central separado aprobado. |

La especificación canónica cubrirá tablas/columnas (tipo, longitud, precisión, escala, default, nulabilidad), constraints, índices, vistas, procedimientos/parámetros, triggers, dominios, excepciones y secuencias sin su valor corriente. Ordenará por claves de catálogo, identificadores normalizados y LF (`CRLF`/`CR` → `LF`). `NULL` y ausencia se codificarán explícitamente; un objeto eliminado no tiene hash vigente. El trigger puede registrar auditoría sin Agent, pero no certificará un hash SHA-256 nuevo hasta la intervención del flujo .NET: ésa es una limitación explícita, no una divergencia de contrato.

### D6. Atomicidad, historial y contrato central

El futuro ejecutor abre una sesión dedicada, adquiere bloqueo, establece contextos, ejecuta DDL y dentro de la misma transacción actualiza hashes, historial, omisiones y libera bloqueo. No emite commits intermedios. Firebird ejecuta triggers DDL en la transacción del DDL; el diseño deberá validar en Firebird 3 que la secuencia DDL dependiente requerida funciona dentro de una sola transacción antes de aprobar el ejecutor.

La consolidación local usa `ID_OPERACION` como idempotency key: almacena script oficial, auditorías locales exactas y marca de consolidado. Si se confirma localmente y cae la comunicación, una consulta posterior devuelve el mismo resultado sin DDL. `DB_PUBLICACIONES_MIGRACIONES` y `DB_PUBLICACIONES_AUDITORIAS` no cambian; cualquier campo adicional central exige otro change.

## Riesgos / compensaciones

- [El cálculo SHA-256 requiere Agent] → el trigger conserva auditoría autónoma y el estado queda pendiente de hash hasta procesamiento controlado.
- [DDL trigger puede omitirse con herramientas que suprimen triggers] → documentar privilegios, operación y reconciliación; no tratar eventos como única evidencia.
- [Un crash deja bloqueo] → recuperación explícita auditada, sin TTL que libere operaciones vivas.
- [Metadatos Firebird tienen matices por versión/charset] → congelar formato canónico y probar bases equivalentes/objetos de todas las clases antes de interoperar.
- [No se ejecutaron fixtures por ausencia de credenciales] → todas las pruebas se marcan pendientes, no aprobadas.

## Plan de migración

1. Implementar los archivos cliente y su suite exclusivamente en una base Firebird 3 descartable creada desde fixtures.
2. Verificar instalación no destructiva, baseline, DDL/rollback, concurrencia y hashes entre dos fixtures equivalentes.
3. Revisar los resultados con el contrato central sin modificarlo; abrir change separado si aparece una incompatibilidad.
4. Recién en changes posteriores implementar Agent, ejecutor, publicación y reconciliación; no hay despliegue ni rollback automático sobre las cuatro bases del operador.

## Preguntas abiertas

- Decidir, a partir de pruebas de catálogo, si `DB_VERSIONES_OBJETOS` y `DB_OBJETOS_DESCARTADOS` conservan una semántica no duplicada respecto de hashes, historial y reglas de exclusión.
- Confirmar con una instalación Firebird 3 descartable el conjunto exacto de eventos `DDL_TRIGGER` para constraints, índices, secuencias y `RECREATE` antes de cerrar los scripts.
