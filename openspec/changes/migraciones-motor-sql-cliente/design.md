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

- Ejecutar pruebas sobre bases operativas, crear código C#, API, SignalR, publicación, selección/optimización, ejecutor o reconciliación. Los scripts SQL cliente y sus pruebas descartables sí forman parte de este cambio.
- Alterar el motor central, su contrato SHA-256 o la arquitectura de proyectos.

## Decisiones

### Historial y recuperación de bloqueos

`DB_HISTORIAL_BLOQUEOS` conserva eventos de adquisición, liberación y recuperación con identidades y propietarios anterior y nuevo, fecha, autor, motivo y evidencia según corresponda. No tiene purga automática ni dependencias de usuarios. Los participantes ordinarios no pueden modificar ni borrar el historial y el acceso a recuperación se restringe explícitamente. La actualización y el evento son atómicos y no hacen commit interno. La evidencia no demuestra por sí sola inactividad: el futuro ejecutor debe verificarla, diagnosticar transacciones, comprobar el resultado anterior y autorizar la recuperación. TTL, antigüedad, ausencia de heartbeat y desconexión de SignalR no son criterios suficientes.

### D1. Organización, tipos e instalación

La implementación se aloja en `database/migraciones/client/`: `install.sql`, `domains.sql`, `exceptions.sql`, `schema.sql`, `procedures.sql`, `triggers.sql` y `seed.sql`. `install.sql` ejecutará, con `isql`, dominios → excepciones → esquema → procedimientos → triggers inactivos/activos → seed → `COMMIT`. Usará Dialect 3; textos de metadatos serán UTF8 y hashes/UUID ASCII, incluso cuando la base sea ISO8859_1. Los dos procedimientos de metadatos, su integración y `canonicalizacion.md` son propiedad exclusiva de `migraciones-metadatos-estructurales`; este change depende de esa entrega verificada y no desarrolla componentes duplicados.

La instalación crea los objetos y activa la auditoría antes de admitir DDL de negocio; requiere ventana de mantenimiento o exclusión efectiva de otras conexiones hasta confirmar su activación. Deja `DB_CONFIGURACIONES` en `PENDIENTE`, no inicializada. Un flujo futuro toma una instantánea consistente, detecta auditorías concurrentes y sólo confirma `INICIALIZADA` tras validar baseline y ausencia de cambios no incorporados; ante interferencia reintenta. Publicación y despliegue requieren estado inicializado. No almacena rutas ni credenciales.

### D2. Modelo relacional propuesto y clasificación de tablas

| Tabla original | Decisión y justificación |
|---|---|
| `DB_MIGRACIONES` | Conservar simplificada: PK identity, operación/script oficial, fecha UTC, identificador de operación, origen y consolidación; elimina FK/columna de usuario. |
| `DB_MIGRACIONES_OBJETOS` | Conservar: hija FK de migración, PK identity y `UNIQUE(migración,tipo,nombre)`; guarda tipo de cambio, hash previo/resultante y orden. |
| `DB_MIGRACIONES_OMITIDOS` | Conservar: hija FK de migración; `UNIQUE(migración,tipo,nombre)` y referencia lógica al script posterior. |
| `DB_BLOQUEO_DEPLOY` | Rediseñar: una sola fila con PK constante, `ID_OPERACION` ASCII único, propietario técnico/fecha y estado diagnóstico; sin FK a usuarios ni TTL liberador. |
| `DB_AUDITORIA_CAMBIOS` | Conservar: identity nativa, evento/tipo/nombre, SQL BLOB UTF8, fecha, `CURRENT_USER` y contexto SYSTEM; `NOMBRE_CHANGE` opcional; sin `COD_USUARIO_DB`. Índices para pendientes/objeto. |
| `DB_HASHES_OBJETOS` | Conservar: `UNIQUE(tipo,nombre)`, SHA-256 ASCII, versión/cobertura canónica y fecha. Ausencia representa baja/inexistencia. |
| `DB_VERSIONES_OBJETOS` | Conservar: registra una versión exclusivamente local por identidad `(tipo,nombre)` de cada objeto interno del motor, separada del historial y hashes de negocio. La relación con `DB_OBJETOS_CLIENTE` y `DB_CAMBIOS_OBJETOS_CLIENTES` centrales es lógica, sin FK entre bases. El catálogo central actual no define una versión equivalente: no se infiere correspondencia ni sincronización; su contrato requiere un change central posterior. |
| `DB_CONFIGURACIONES` | Conservar con PK singleton: entorno y versión de baseline, sin usuario/credencial. |
| `DB_REGLAS_EXCLUSION` | Conservar local y directa, con PK identity, tipo/nombre o patrón justificado, activo y descripción; sin réplica/staging. |
| `DB_OBJETOS_DESCARTADOS` | Conservar provisionalmente, PK `(tipo,nombre)`, sin usuario; decisión operativa específica distinta de reglas configuradas. Su descarte, recuperación y auditoría requieren análisis completo antes de cualquier propuesta de fusión y aprobación explícita. |
| `DB_SEMI_*`, `DB_USUARIOS`, `DB_ROLES_USUARIOS`, `DB_PREREQUISITOS_LOC` | Eliminar: staging, autenticación, autorización, sincronización y prerrequisitos quedan fuera del diseño. |

Las FKs son únicamente internas: detalles y omisiones hacia migración. No habrá FK a repositorio, usuarios, bases remotas ni archivos. Los índices finales cubrirán búsqueda por operación, auditorías pendientes y `(tipo,nombre)`; se precisarán en implementación con pruebas de plan/volumen.

### D3. Procedimientos originales

Inventario individual: C = conservar, S = simplificar, N = trasladar funcionalidad a .NET futuro, E = eliminar, A = análisis adicional. La clasificación no autoriza perder reglas de negocio.

| Procedimiento `SPDB_` | Clase | Procedimiento `SPDB_` | Clase |
|---|---|---|---|
| SPLIT_OBJETOS_DB | A | CREAR_HASH_OBJETO | S |
| LIMPIAR_BLOQUEO_EXPIRADO | E | INICIAR_MIGRACION | N |
| FINALIZAR_MIGRACION | N | ACTIVAR_EN_MIGRACION | S |
| DESACTIVAR_EN_MIGRACION | S | LISTAR_MIGRACIONES | S |
| LISTAR_OBJETOS_MIGRACION | S | ARMAR_SCRIPTS_APLICADOS | N |
| LOGIN_USUARIO | E | LISTAR_CAMBIOS_PENDIENTES | S |
| CARGAR_SEMI_USUARIOS_ROLES | E | DIFERENCIAS_USUARIOS_ROLES | E |
| SINCRONIZAR_USUARIOS | E | CARGAR_SEMI_OBJETOS | E |
| DIFERENCIAS_OBJETOS | N | MARCAR_VERSION_OBJETO | S |
| OPTIMIZAR_CAMBIOS_LOC | N | CARGAR_SEMI_CAMBIOS_LOC | E |
| ALTERNAR_SELECCION_LOC | N | FINALIZAR_SELECCION_LOC | N |
| LISTAR_SELECCION_LOC | N | REGISTRAR_MIGRACION_LOCAL | N |
| CONFIGURAR_ENTORNO | S | CONFIGURAR_USUARIO_DEF | E |
| OBTENER_CONFIGURACION | S | NOTIFICAR_CAMBIOS_CLIENTE | N |
| NOTIFICAR_MIGRACIONES | N | ESTADO_BLOQUEO_DEPLOY | S |
| LIBERAR_BLOQUEO_DEPLOY | S | RESUMEN_INICIO | N |
| CARGAR_SEMI_REGLAS | E | DIFERENCIAS_REGLAS | N |
| SINCRONIZAR_REGLAS | N | MARCAR_DESCARTADO | S |
| DESMARCAR_DESCARTADO | S | LISTAR_OBJETOS_DESCARTADOS | S |
| LISTAR_TIPOS_OBJETO_DDL | S | ADOPTAR_CAMBIOS_CHANGE | N |
| CANCELAR_SELECCION_LOC | N | EXISTE_OBJETO_DB | S |
| EJECUTAR_PREREQUISITO | E | LISTAR_PREREQUISITOS_LOC | E |
| MARCAR_PREREQ_SUBIDO | E | | |

Preservar en backlog secuenciación y prevención de duplicados, detección de cambios pendientes, criterios de omisión de objetos obsoletos, optimización de cambios, selección coherente por objeto y change, identidad y trazabilidad de auditorías, y recuperación explícita de descartes. Confirmar cada regla contra el código antes de su implementación.


La adquisición atómica del bloqueo se realizará desde .NET con una transacción y una inserción/actualización protegida por la PK única; Firebird aporta el conflicto de escritura. El registro persistente no sustituye el bloqueo transaccional. La recuperación exige confirmar que el poseedor no está activo y dejar evidencia; no hay expiración automática para migraciones largas.

El catálogo central actual identifica objetos por `COD_OBJETO` y `(TIPO_OBJETO, NOMBRE_OBJETO)`, pero sus tablas de objetos y cambios no definen número de versión. La versión local no representa un `COD_OBJETO` ni una versión central y no habilita replicación. Cualquier asociación y sincronización versionada se definirá y aprobará en un change central separado antes de implementarla.

### D4. Trigger DDL y sesiones

`DDL_AUDITAR_DB` será un trigger `BEFORE/AFTER ANY DDL STATEMENT` evaluado con ambos momentos: BEFORE conserva texto/evento y permite veto; AFTER es el único punto para observar metadatos resultantes. Se usará la combinación mínima necesaria y el mismo límite transaccional; auditoría e información de migración se revierten con el DDL. Se registran `CREATE`, `ALTER`, `DROP`, `CREATE OR ALTER`, `RECREATE`, dominios, constraints, índices y secuencias según el namespace `DDL_TRIGGER`; `RECREATE` puede generar DROP y CREATE, por lo que cada evento debe conservarse como auditoría separada.

No se utilizará transacción autónoma: preservaría intentos fallidos y rompería el requisito de rollback. El trigger no será la única fuente durable de cambios: el futuro ejecutor graba historial y hashes en la misma transacción de negocio. El `POST_EVENT` original queda fuera; un consumidor futuro no depende de él.

Sólo `USER_SESSION.EN_MIGRACION` y `USER_SESSION.OPENSPEC_CHANGE` sobreviven. El ejecutor los establece y limpia con `finally` en sesión dedicada sin pooling; rollback a savepoint no restaura contextos, por lo que limpiar es obligatorio antes de reutilizar conexión. Son etiquetas de flujo, nunca autorización.

### D5. Hashes: alternativas y recomendación

La implementación y verificación de extracción y canonicalización se realizan exclusivamente en `migraciones-metadatos-estructurales`. El procedimiento seleccionable devuelve `SECCION`, `CLAVE`, `PROPIEDAD` y `VALOR` por elemento; el consumidor reúne las filas y calcula SHA-256 según el contrato versionado de ese change. Este motor consume su resultado sin duplicar la implementación.

| Alternativa | Resultado |
|---|---|
| A. SHA-256 en Firebird 3 sin dependencias | No viable: la referencia Firebird 3 sólo define `HASH(string)` como `BIGINT`; el algoritmo original no cumple `CHAR(64)` SHA-256. No se añadirán UDFs. |
| B. Canonizar en Firebird y SHA-256 en .NET | Recomendada: consulta determinista de catálogos, orden y normalización definidos; Agent calcula bytes UTF8 y SHA-256 hexadecimal minúsculo. Conserva contrato central sin dependencia nativa. |
| C. Conservar algoritmo original/adaptar central | Rechazada: cambia silenciosamente un contrato central archivado y no asegura 64 hexadecimales; sólo sería posible con change central separado aprobado. |

La especificación canónica cubrirá tablas/columnas (tipo, longitud, precisión, escala, default, nulabilidad), constraints, índices, vistas, procedimientos/parámetros, triggers, dominios, excepciones y secuencias sin su valor corriente. Ordenará por claves de catálogo, identificadores normalizados y LF (`CRLF`/`CR` → `LF`). `NULL` y ausencia se codificarán explícitamente; un objeto eliminado no tiene hash vigente. El trigger puede registrar auditoría sin Agent, pero no certificará un hash SHA-256 nuevo hasta la intervención del flujo .NET: ésa es una limitación explícita, no una divergencia de contrato.

`HASH_LOCAL` es la última referencia estructural reconocida localmente; `HASH_ACTUAL` se calcula sobre metadatos presentes y `HASH_OFICIAL` es la última versión publicada en el repositorio. DDL directo registra auditorías sin sobrescribir `HASH_LOCAL`. Se conservan versiones de canonicalización; hashes de versiones diferentes no son comparables sin recálculo explícito.

Para varias auditorías de un objeto, no se reconstruyen estados intermedios a partir del catálogo actual. Una publicación parcial sólo es segura si se dispone de evidencia inmutable suficiente de la estructura exacta seleccionada; en caso contrario se rechaza o se publica el conjunto completo hasta un límite coherente. La futura preparación captura IDs exactos, hash resultante y versión; antes de confirmar revalida que no cambió el objeto ni su conjunto de auditorías. Si hay cambio posterior a confirmación central, la consolidación registra el hash publicado y las auditorías exactas incluidas sin marcar como incluidas las posteriores; conserva éstas pendientes, nunca sustituye la referencia publicada por el hash actual y detecta discrepancias. La evidencia de preparación durable necesaria es responsabilidad de una etapa posterior, sin staging SQL aquí.

### D6. Atomicidad, historial y contrato central

El futuro ejecutor adquiere el bloqueo en una transacción independiente y lo confirma antes de iniciar la transacción de migración. En sesión dedicada valida operación y propiedad, ejecuta DDL y confirma juntos hashes, historial, omisiones y liberación. No hay commits intermedios de negocio. Ante rollback o caída subsiste el bloqueo confirmado; liberación o recuperación exige verificar identidad y resultado conocido. El bloqueo sólo coordina participantes: para DDL directo se requiere una ventana de mantenimiento o control de privilegios y, además, revalidar auditorías y metadatos antes de confirmar. El contexto no autoriza ni impide DDL ajeno. Validar las limitaciones reales de DDL dependiente en Firebird 3.

La consolidación local usa `ID_OPERACION` como idempotency key: almacena script oficial, auditorías locales exactas y marca de consolidado. Si se confirma localmente y cae la comunicación, una consulta posterior devuelve el mismo resultado sin DDL. `DB_PUBLICACIONES_MIGRACIONES` y `DB_PUBLICACIONES_AUDITORIAS` no cambian; cualquier campo adicional central exige otro change.

## Riesgos / compensaciones

- [El cálculo SHA-256 requiere Agent] → el trigger conserva auditoría autónoma y el estado queda pendiente de hash hasta procesamiento controlado.
- [DDL trigger puede omitirse con herramientas que suprimen triggers] → documentar privilegios, operación y reconciliación; no tratar eventos como única evidencia.
- [Un crash deja bloqueo] → recuperación explícita auditada, sin TTL que libere operaciones vivas.
- [Metadatos Firebird tienen matices por versión/charset] → congelar formato canónico y probar bases equivalentes/objetos de todas las clases antes de interoperar.
- [Verificación parcial] → sólo se consideran aprobadas las tareas y pruebas registradas en `tasks.md`; la cobertura de metadatos depende del change separado.

## Plan de migración

1. Implementar los archivos cliente y su suite exclusivamente en una base Firebird 3 descartable creada desde fixtures.
2. Verificar instalación no destructiva, baseline, DDL/rollback, concurrencia y hashes entre dos fixtures equivalentes.
3. Revisar los resultados con el contrato central sin modificarlo; abrir change separado si aparece una incompatibilidad.
4. Recién en changes posteriores implementar Agent, ejecutor, publicación y reconciliación; no hay despliegue ni rollback automático sobre las cuatro bases del operador.

## Preguntas abiertas

- Analizar completamente descarte, recuperación y auditoría originales; cualquier fusión exige demostrar equivalencia y aprobación.
- Confirmar con una instalación Firebird 3 descartable el conjunto exacto de eventos `DDL_TRIGGER` para constraints, índices, secuencias y `RECREATE` antes de cerrar los scripts.
