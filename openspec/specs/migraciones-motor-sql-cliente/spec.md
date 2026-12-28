# migraciones-motor-sql-cliente Specification

## Purpose
Proveer un motor Firebird local autónomo y compatible con el repositorio central para registrar cambios estructurales, preservar historial de migraciones y proteger el despliegue por base.

## Requirements

### Requirement: Instalación cliente preserva la baseline
El motor SHALL instalarse con `isql` en Firebird 3/Dialect 3 sobre una base cliente existente con charset predeterminado ISO8859_1. SHALL crear sólo sus metadatos: los textos generales heredan el charset predeterminado y SHA-256/UUID usan ASCII; el charset UTF8 de conexión no impone almacenamiento UTF8. No modificará objetos ni datos de negocio y no se autoejecutará desde API ni Agent.

#### Scenario: Instalación sobre fixture cliente
- **WHEN** un operador instala el motor en una fixture cliente compatible
- **THEN** se conservan sin alteración los objetos y datos de negocio previos y se crean únicamente los objetos documentados del motor

#### Scenario: Activación de auditoría
- **WHEN** finaliza la instalación SQL
- **THEN** la auditoría queda activa y la baseline permanece pendiente hasta su inicialización funcional y validación posteriores

### Requirement: Auditoría DDL autónoma y transaccional
El motor SHALL registrar de manera autónoma los DDL de negocio auditables con evento, tipo, nombre, texto SQL, fecha, identidad nativa Firebird y `OPENSPEC_CHANGE` opcional. SHALL respetar exclusiones y la marca de migración, no depender de usuario aplicativo, API ni Agent, y revertir su evidencia junto con la transacción DDL que se revierte.

#### Scenario: DDL directo confirmado
- **WHEN** un operador confirma un CREATE, ALTER o DROP auditable fuera de una migración controlada
- **THEN** se conserva una auditoría local con su información de contexto y cambio OpenSpec si fue establecido

#### Scenario: DDL revertido
- **WHEN** la transacción que contiene un DDL auditable hace rollback
- **THEN** no queda una auditoría confirmada ni un cambio de hash durable de esa operación

#### Scenario: DDL durante migración controlada
- **WHEN** un ejecutor futuro establece `EN_MIGRACION` en la misma sesión antes de ejecutar DDL
- **THEN** el trigger no registra una auditoría ordinaria duplicada

### Requirement: Contrato de hashes cliente compatible
El motor SHALL representar hashes locales como SHA-256 hexadecimal minúsculo de 64 caracteres ASCII, compatible con el contrato central. SHALL utilizar la representación canónica determinista entregada por `migraciones-metadatos-estructurales` y distinguir objeto inexistente o eliminado de un hash estructural, sin incluir el valor corriente de una secuencia.

#### Scenario: Bases equivalentes
- **WHEN** dos bases con la misma baseline estructural se canonizan bajo la versión admitida
- **THEN** producen el mismo hash SHA-256 para cada objeto incluido

#### Scenario: Baja de objeto
- **WHEN** se confirma la eliminación de un objeto controlado
- **THEN** su historial conserva el hash anterior cuando corresponda y el estado vigente expresa ausencia, no un hash ficticio

### Requirement: Despliegue exclusivo y recuperable
El motor SHALL mantener un bloqueo lógico persistente, exclusivo por base y asociado a una operación identificable. SHALL adquirirlo atómicamente, impedir dos adquisiciones concurrentes y requerir liberación explícita o recuperación controlada; una expiración temporal no SHALL liberar automáticamente una operación activa.

#### Scenario: Dos agentes concurrentes
- **WHEN** dos conexiones intentan iniciar un despliegue en la misma base
- **THEN** sólo una adquiere el bloqueo y la otra recibe un resultado de conflicto sin ejecutar DDL

#### Scenario: Agente desconectado
- **WHEN** el agente que poseía un bloqueo se desconecta o cae
- **THEN** el bloqueo permanece visible para diagnóstico hasta que un flujo autorizado determine su recuperación

### Requirement: Evidencia de recuperación de bloqueo
El motor SHALL conservar historial durable de adquisición, liberación y recuperación, inmutable para participantes ordinarios y sin purga automática. La recuperación SHALL exigir identidad anterior, nueva identidad y propietario, autor, motivo y evidencia no vacíos; SHALL serializarse y registrar el cambio y evidencia en una transacción sin commit interno. El acceso al procedimiento SHALL estar restringido.

#### Scenario: Precondición del ejecutor
- **WHEN** el futuro ejecutor autoriza una recuperación
- **THEN** verifica inactividad real y resultado anterior; evidencia, TTL, antigüedad, heartbeat o SignalR no demuestran por sí solos inactividad

#### Scenario: Recuperación fallida o revertida
- **WHEN** falla una validación o se revierte la transacción de recuperación
- **THEN** permanecen el bloqueo anterior y el historial sin un evento de recuperación confirmado

#### Scenario: Recuperaciones concurrentes
- **WHEN** dos conexiones intentan recuperar la misma identidad anterior
- **THEN** como máximo una confirma la recuperación y su evidencia

### Requirement: Baseline inicializada antes de operar
El motor SHALL distinguir instalación e inicialización y conservar su estado explícito. Publicaciones y despliegues futuros SHALL rechazar una baseline pendiente. La auditoría SHALL estar activa durante la inicialización y cualquier interferencia SHALL impedir su confirmación hasta revalidar.

#### Scenario: DDL concurrente con baseline
- **WHEN** un DDL auditable ocurre durante la captura inicial
- **THEN** queda registrado y la inicialización no se confirma sin incorporar o resolver el cambio

### Requirement: Referencias estructurales diferenciadas
El contrato SHALL distinguir `HASH_LOCAL`, `HASH_ACTUAL` y `HASH_OFICIAL`. Un DDL directo SHALL NOT actualizar automáticamente `HASH_LOCAL`. Las auditorías posteriores a una publicación SHALL permanecer pendientes y no SHALL suponerse reconstruibles estados intermedios sin evidencia.

#### Scenario: Cambio posterior a publicación
- **WHEN** se consolida una publicación y existen auditorías posteriores para el mismo objeto
- **THEN** se registra la referencia publicada y sólo las auditorías incluidas, conservando las posteriores pendientes

### Requirement: Versiones del motor y descartes
El motor SHALL conservar `DB_VERSIONES_OBJETOS` para versiones exclusivamente locales de sus propios objetos, identificadas por tipo y nombre, y `DB_OBJETOS_DESCARTADOS` para decisiones operativas distintas de exclusiones configuradas. La relación con el catálogo central SHALL ser lógica y SHALL NOT suponer una versión central equivalente ni implementar sincronización versionada; su contrato requiere un change central posterior.

#### Scenario: Referencia a objeto interno
- **WHEN** se registra una versión de objeto del motor
- **THEN** su identidad es distinguible del historial y hashes de objetos de negocio

#### Scenario: Catálogo central sin versión equivalente
- **WHEN** se compara una versión interna local con los catálogos centrales actuales
- **THEN** se conserva como versión local y no se infiere equivalencia ni sincronización con una versión central inexistente

### Requirement: Historial local y consolidación idempotente
El motor SHALL conservar la migración aplicada, sus objetos, hashes pertinentes, omisiones y fecha. SHALL admitir que una publicación central confirmada se consolide localmente de manera idempotente por identidad de operación, script oficial e identificadores exactos de auditorías, sin repetir DDL de origen.

#### Scenario: Reintento posterior a desconexión
- **WHEN** la consolidación local se confirma pero se interrumpe la comunicación antes de informar el resultado
- **THEN** un reintento con la misma operación reconoce el resultado local sin volver a ejecutar DDL

#### Scenario: Divergencia inesperada
- **WHEN** la verificación futura detecta una diferencia no asociada a una operación conocida
- **THEN** el motor expone el diagnóstico y no corrige automáticamente el objeto

### Requirement: Catálogo cliente sin herencia JK3
El motor SHALL excluir tablas `DB_SEMI_*`, usuarios, roles, prerrequisitos, autenticación propia y dependencias JK3. Las exclusiones se administrarán localmente sin staging y los contextos de sesión se limitarán a `EN_MIGRACION` y `OPENSPEC_CHANGE`, sin constituir autorización.

#### Scenario: Inspección de instalación
- **WHEN** se inspecciona una instalación cliente terminada
- **THEN** no existen tablas de staging, tablas de usuarios/roles, prerrequisitos ni objetos que dependan de JK3

#### Scenario: Reutilización de conexión
- **WHEN** una conexión reutilizable finaliza una operación de migración
- **THEN** sus contextos de sesión quedan explícitamente limpiados antes de devolverla al pool

### Requirement: Exclusión de auditoría por inventario explícito
El motor SHALL omitir de la auditoría DDL, por ser internos, sólo los objetos que el inventario canónico clasifica como `INTERNO` por tipo y nombre exactos. Un objeto de negocio SHALL auditarse aunque comparta prefijo con el motor, salvo regla de exclusión, descarte o migración controlada.

#### Scenario: Objeto de negocio con prefijo del motor
- **WHEN** se confirma un DDL sobre un objeto de negocio llamado con prefijo `DB_`, `SPDB_`, `EX_` o `DDL_`
- **THEN** se conserva su auditoría y el inventario lo clasifica como objeto de negocio

#### Scenario: Objeto interno
- **WHEN** se confirma un DDL sobre un objeto incluido en el inventario interno
- **THEN** no se registra auditoría de negocio y el inventario lo clasifica `INTERNO`

#### Scenario: Mismo nombre con otro tipo
- **WHEN** un objeto de negocio comparte nombre con uno interno pero es de otro tipo
- **THEN** se audita como objeto de negocio

### Requirement: Cobertura de eventos de auditoría
El motor SHALL auditar los eventos de creación, modificación y eliminación de tablas, vistas, procedimientos, triggers, dominios, excepciones, índices y secuencias, para cada evento que Firebird 3 admita en ese tipo.

#### Scenario: Modificación de cada tipo
- **WHEN** se confirma una modificación admitida de un objeto de negocio de cualquiera de esos tipos
- **THEN** existe una auditoría con evento, tipo, nombre y texto SQL de esa modificación

### Requirement: Entorno local explícito
El motor SHALL instalarse sin entorno definido. SHALL permitir configurarlo una sola vez como `DEV`, `PROD_A` o `PROD_B`, y SHALL impedir que la baseline quede inicializada mientras falte.

#### Scenario: Instalación nueva
- **WHEN** finaliza la instalación
- **THEN** el entorno consta como no definido y la baseline como pendiente

#### Scenario: Configuración válida
- **WHEN** el operador configura un entorno admitido en una base que no lo tiene
- **THEN** la base conserva ese entorno y coincide con uno sembrado en el repositorio central

#### Scenario: Cambio o valor inválido
- **WHEN** se intenta configurar un valor no admitido o distinto del ya definido
- **THEN** el motor rechaza la operación y conserva el valor existente

#### Scenario: Baseline sin entorno
- **WHEN** se intenta marcar inicializada la baseline sin entorno definido
- **THEN** el motor lo rechaza y ningún despliegue puede adquirir el bloqueo

### Requirement: Operación del bloqueo con privilegio mínimo
Un usuario técnico SHALL poder adquirir, consultar, recuperar y liberar el bloqueo con sólo el permiso de ejecución de esos procedimientos. SHALL NOT obtener por ello escritura directa sobre el bloqueo ni su historial. La instalación SHALL NOT crear usuarios ni roles ni conceder esa ejecución a `PUBLIC`.

#### Scenario: Usuario técnico autorizado
- **WHEN** un usuario que sólo tiene permiso de ejecución completa un ciclo de adquisición, consulta, recuperación y liberación
- **THEN** todas las operaciones funcionan y registran su historial

#### Scenario: Escritura directa
- **WHEN** ese mismo usuario intenta escribir directamente en el bloqueo o su historial
- **THEN** el motor rechaza la operación por falta de privilegio

#### Scenario: Usuario sin autorización
- **WHEN** un usuario sin permiso de ejecución invoca un procedimiento de bloqueo
- **THEN** el motor rechaza la operación sin efectos

### Requirement: Identidad canónica de operación local
El motor SHALL aceptar como identidad de operación sólo un UUID hexadecimal en minúsculas con formato 8-4-4-4-12, igual que el repositorio central. SHALL rechazar otras representaciones sin normalizarlas.

#### Scenario: Representación no canónica
- **WHEN** una adquisición, recuperación o migración usa un UUID con mayúsculas, caracteres no hexadecimales o guiones en otra posición
- **THEN** el motor la rechaza sin modificar el bloqueo ni el historial

### Requirement: Fechas en hora local de Argentina en el motor cliente
Las fechas del motor cliente SHALL representar la hora local de Argentina, y SHALL NOT identificarse como UTC en nombres de columnas, dominios ni parámetros. Al insertar una fila, una fecha omitida que tenga valor predeterminado SHALL tomar la hora local del servidor. Las demás SHALL ser informadas por el procedimiento o componente que realiza el cambio.

#### Scenario: Fecha generada
- **WHEN** el motor registra una auditoría, un evento de bloqueo, un alta con fecha omitida o la configuración del entorno
- **THEN** el valor almacenado coincide con la hora local de Argentina que marca el servidor durante la operación, con tolerancia de un segundo

#### Scenario: Nombres instalados
- **WHEN** se inspecciona el catálogo de una instalación nueva
- **THEN** ninguna columna, dominio ni parámetro del motor contiene el sufijo `_UTC`

#### Scenario: Auditoría de un DDL directo
- **WHEN** un usuario confirma un DDL auditable desde cualquier herramienta
- **THEN** su auditoría contiene la hora local de Argentina que marca el servidor durante el evento

#### Scenario: Restauración de un backup
- **WHEN** se respalda y restaura la base
- **THEN** las fechas almacenadas son idénticas a las originales

### Requirement: Zona horaria y reloj del servidor del motor cliente
El servidor Firebird del motor cliente SHALL tener configurada la zona horaria de Argentina y su reloj sincronizado con una fuente de hora confiable. Ambos SHALL verificarse por separado antes de instalar con datos reales y después de cambiar el servidor, su zona o su fuente de hora. El motor SHALL NOT suponerse capaz de detectar una configuración incorrecta.

#### Scenario: Servidor verificado
- **WHEN** la zona configurada es la de Argentina y la hora del servidor difiere como máximo cinco segundos de la referencia
- **THEN** el servidor se considera apto y se registran la zona, la diferencia medida, la referencia y la fecha de la verificación

#### Scenario: Zona distinta con la misma hora
- **WHEN** la hora coincide pero la zona configurada no es la de Argentina
- **THEN** el servidor no se considera apto hasta corregir la zona y repetir la verificación

#### Scenario: Reloj desviado
- **WHEN** la zona es correcta pero la diferencia con la referencia supera el límite
- **THEN** el servidor no se considera apto hasta corregir el reloj y repetir la verificación

### Requirement: Intercambio de fechas con .NET en el motor cliente
Un componente .NET SHALL convertir estas fechas entre UTC y la zona horaria de Argentina de forma explícita, sin depender de la zona del equipo donde se ejecuta. SHALL escribir sólo a partir de un instante UTC inequívoco. Al leer, SHALL obtener un instante UTC únicamente cuando la hora local corresponde a uno solo; SHALL NOT elegir en silencio un instante para una hora ambigua ni ajustar una inexistente.

#### Scenario: Ida y vuelta con hora local única
- **WHEN** un componente .NET registra como fecha de aplicación un instante UTC cuya hora de Argentina no es ambigua, y luego lo lee
- **THEN** la lectura recupera el instante original, con la precisión de Firebird

#### Scenario: Escritura en una hora repetida
- **WHEN** el instante UTC corresponde a una hora de Argentina que ocurre dos veces por un cambio horario
- **THEN** se guarda esa hora local y no se garantiza recuperar el instante original

#### Scenario: Lectura de una hora ambigua
- **WHEN** se lee una hora local que corresponde a dos instantes UTC
- **THEN** se conserva la hora local, se la informa como ambigua con sus dos instantes posibles y no se devuelve uno como cierto

#### Scenario: Lectura de una hora inexistente
- **WHEN** se lee una hora local omitida por un cambio horario
- **THEN** se conserva la hora local, se la informa como inexistente sin instante UTC y no se modifica el registro

#### Scenario: Escritura sin instante inequívoco
- **WHEN** se intenta escribir una fecha .NET que no está identificada como UTC ni incluye su desplazamiento
- **THEN** el componente la rechaza antes de enviarla a la base

### Requirement: Fecha de actualización de hashes locales
`FECHA_ACTUALIZACION` de `DB_HASHES_OBJETOS` SHALL representar el último cambio de los hashes, la existencia o la versión de canonicalización de la fila. En un alta, el motor SHALL asignarla si se omite. En una modificación, el componente que cambia la fila SHALL informarla en la misma sentencia; el motor no la renueva ni rechaza su omisión.

#### Scenario: Alta de un hash
- **WHEN** se inserta una fila sin informar la fecha
- **THEN** toma la hora local del servidor

#### Scenario: Modificación o baja lógica
- **WHEN** el componente que inicializa la baseline, consolida o refresca el estado modifica la fila
- **THEN** informa la fecha del cambio en la misma sentencia

#### Scenario: Fecha omitida al modificar
- **WHEN** una modificación no informa la fecha
- **THEN** la fila conserva la fecha anterior, que no representa ese último cambio

#### Scenario: DDL directo
- **WHEN** se confirma un DDL directo
- **THEN** la auditoría registra su fecha, y ni los hashes ni su fecha de actualización cambian automáticamente

### Requirement: Fechas anteriores al contrato en el motor cliente
Los registros de una base instalada antes de este contrato SHALL permanecer sin conversión ni corrección automática. La presencia de columnas con sufijo `_UTC` SHALL identificar esa instalación.

#### Scenario: Base anterior
- **WHEN** se inspecciona una base instalada con la versión anterior
- **THEN** sus columnas `_UTC` la identifican y sus registros permanecen sin cambios
