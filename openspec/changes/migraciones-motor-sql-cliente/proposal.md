# Propuesta

## Motivo

El repositorio central ya define hashes SHA-256 y publicaciones confirmadas, pero las bases cliente aún no cuentan con un motor autónomo compatible que preserve auditoría DDL, historial local, exclusiones y bloqueo sin heredar staging, usuarios ni dependencias JK3. Se necesita diseñar su adaptación verificable para Firebird 3 antes de implementar el Agent y el ejecutor .NET.

## Cambios

- Incorporar historial durable e inmutable de adquisición, liberación y recuperación de bloqueos. Firebird valida identidad y registra evidencia atómicamente; el futuro ejecutor verifica inactividad y autorización.

- Diseñar el motor SQL cliente instalable con `isql` sobre una baseline de negocio existente, sin modificar sus objetos ni sus datos.
- Adaptar selectivamente el catálogo FirebirdMigraciones original (commit `4e03c9608aeacb5ed8dee339f669fee54e343718`), eliminando `DB_SEMI_*`, usuarios/roles, prerrequisitos y dependencias JK3.
- Definir el modelo local para historial, objetos afectados u omitidos, auditorías DDL, hashes locales, exclusiones, configuración de entorno y bloqueo exclusivo por base.
- Diseñar un trigger DDL autónomo, transaccional y con asociación opcional a `OPENSPEC_CHANGE`, sin `COD_USUARIO_DB` ni necesidad de API/Agent.
- Establecer el contrato local de consolidación idempotente con `DB_PUBLICACIONES_MIGRACIONES` y `DB_PUBLICACIONES_AUDITORIAS` del repositorio central.
- Recomendar el cálculo de hashes: Firebird 3 sólo documenta `HASH(string)` como `BIGINT`, por lo que no satisface el contrato SHA-256; se canonizarán metadatos en Firebird y el futuro Agent calculará SHA-256 en .NET, sin cambiar el contrato central.
- **BREAKING**: no se conservarán autenticación SQL, staging, sincronización de usuarios/roles, prerrequisitos, expiración automática del bloqueo ni procedimientos de orquestación de aplicación.

## Capacidades

### Nuevas capacidades

- `migraciones-motor-sql-cliente`: Motor Firebird local autónomo para auditoría DDL, historial, bloqueo y metadatos de migraciones compatible con el repositorio central.

### Capacidades modificadas

- Ninguna.

## Impacto

La alternativa B queda aprobada: extracción determinista y canonicalización versionada, UTF8 y SHA-256 en .NET. El SQL conserva separadas las referencias local, actual y oficial, sin actualizar la referencia local por DDL directo. La instalación deja la baseline pendiente y la auditoría activa; la inicialización funcional y los servicios distribuidos pertenecen al backlog. Se conservan `DB_VERSIONES_OBJETOS` para el motor y `DB_OBJETOS_DESCARTADOS` para decisiones operativas.

La versión registrada para cada objeto interno es exclusivamente local, identificada por tipo y nombre. El vínculo con el catálogo central es lógico y no presupone una versión central equivalente; el contrato y la sincronización de versiones centrales requieren un change central posterior.

La extracción, canonicalización, herramienta auxiliar de SHA-256 y sus pruebas se trasladan al change `migraciones-metadatos-estructurales`, cuya finalización verificada es una dependencia de este motor. Ese change reutiliza el borrador existente y es el único propietario de los dos procedimientos de metadatos y su integración; aquí se conserva el resto del motor y su verificación.

La futura implementación se limitará a `database/migraciones/client/` y pruebas SQL descartables. No modifica ahora scripts centrales, C#, endpoints, SignalR, API/Agent, bases de prueba operativas ni contratos centrales. Requerirá una etapa posterior para el ejecutor, publicación y reconciliación distribuida.
