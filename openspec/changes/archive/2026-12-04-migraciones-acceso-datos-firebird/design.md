# Diseño

## Contexto

La API Minimal .NET 7 ya registra sus servicios mediante `AddMigrationApiServices()`, expone `/health` mediante Health Checks y conserva las pruebas sin servicios externos. El Agent usa `AddMigrationAgentServices()`, un Worker y un cliente SignalR resiliente. Actualmente ningún proyecto de Migraciones referencia Firebird ni Dapper; `ElPrado.Data` y `ElPrado.DataFactory` usan ambas dependencias en versiones 10.3.4 y 2.1.72 sobre .NET 7, pero no se reutilizarán por sus acoplamientos al ERP.

Véanse `proposal.md` y los deltas de especificación para la motivación y los contratos. La etapa anterior establece que SignalR y la autenticación del Agent deben seguir funcionando aunque una base local no esté disponible.

## Objetivos / no objetivos

**Objetivos:**

- Proveer factorías Firebird independientes, asíncronas y cancelables para API y Agent.
- Validar la configuración al inicio sin abrir conexiones hasta que una operación o health check lo requiera.
- Incorporar una comprobación de conectividad pequeña, observable y testeable, sin requerir Firebird para el conjunto de pruebas actual.
- Formalizar el uso posterior de conexiones, comandos, transacciones y errores para vertical slices.

**No objetivos:**

- Implementar tablas, procedimientos, DDL, publicación, despliegue, prerrequisitos o la adaptación del motor JK3.
- Crear repositorios CRUD, Unit of Work, un administrador transaccional genérico, nuevos proyectos o dependencias del ERP.
- Cambiar Contracts, enviar cadenas al servidor ni añadir un protocolo SignalR de estado de base de datos.
- Determinar todavía niveles definitivos de aislamiento Firebird ni manipular `USER_SESSION`; una etapa posterior deberá limpiar explícitamente esos contextos en cada sesión dedicada.

## Decisiones

### Factorías por proceso y conexiones efímeras

API alojará `IRepositoryConnectionFactory`/`RepositoryConnectionFactory` y Agent `ILocalConnectionFactory`/`LocalConnectionFactory` bajo `Infrastructure/Firebird/`. Cada factoría se registrará como singleton porque sólo conserva opciones inmutables y construirá un `FbConnection` nuevo por invocación. Abrirá con `OpenAsync(CancellationToken)`, devolverá únicamente conexiones abiertas y liberará el objeto si la apertura falla. Las conexiones y transacciones no serán singletons.

Se permite retornar `FbConnection`: evita una abstracción multibase sin consumidor real y conserva los detalles Firebird donde se necesitan. La factoría no cambiará opciones estáticas de Dapper ni recibirá una cadena arbitraria como parámetro.

Alternativa considerada: reutilizar `FirebirdConnectionFactory` de `ElPrado.DataFactory`. Se descarta por sus referencias al ERP, apertura síncrona y configuración estática global de Dapper. Alternativa: una interfaz genérica de proveedor. Se descarta porque el alcance aprueba exclusivamente Firebird.

### Opciones y construcción de cadenas

Cada proceso tendrá una opción Firebird fuerte y validada al arranque: la API requiere `MigrationRepository`, timeout de conexión y timeout de comando; el Agent requiere `LocalDatabase` y agrega timeout de comando de migración. Los valores iniciales serán 15, 30 y 300 segundos. Las cadenas se leerán mediante la configuración estándar, incluidos `ConnectionStrings__MigrationRepository` y `ConnectionStrings__LocalDatabase`, sin valores reales en `appsettings`.

Antes de abrir, las factorías construirán la cadena con `FbConnectionStringBuilder`: aplicarán `ConnectionTimeout` al builder y usarán el timeout de comando al crear los `CommandDefinition` de Dapper; el timeout de migración queda disponible para el futuro ejecutor de DDL. La conexión habitual conservará/forzará pooling habilitado. Sólo `ILocalConnectionFactory` expondrá una apertura dedicada que derive el builder local y establezca `Pooling = false`; no habrá segunda cadena.

La validación distingue una cadena/configuración ausente o no interpretable de un servidor temporalmente inalcanzable. No se realizará una apertura durante el registro DI ni durante la construcción de hosts, de modo que las pruebas existentes puedan crear el host sin Firebird.

Alternativa considerada: intentar conectarse durante `ValidateOnStart`. Se descarta porque confunde configuración con disponibilidad y bloquearía SignalR en el Agent. Alternativa: dos connection strings para normal/migración. Se descarta por duplicar secretos y permitir divergencia.

### Sonda de conectividad y health checks

La API tendrá un `IHealthCheck` específico que solicita una conexión ordinaria al repositorio y ejecuta `SELECT 1 FROM RDB$DATABASE` con `CommandDefinition`, timeout ordinario y cancelación del Health Check. Los Health Checks estándar de ASP.NET Core usarán tags o predicados: `GET /health` seleccionará sólo liveness sin dependencias externas y `GET /health/ready` seleccionará la comprobación del repositorio. Ambos serán anónimos. Con el proceso operativo, `/health` responderá 200 aunque Firebird esté inaccesible; `/health/ready` responderá 200 si Firebird está disponible y 503 si no lo está. El inicio de la API no dependerá de Firebird.

El Agent tendrá la misma capacidad de sonda local mediante su factoría, invocable y testeable sin un servicio de sondeo paralelo. Mientras no exista un contrato de telemetría de base de datos, el resultado quedará como diagnóstico local y no alterará `IAgentHubConnectionService`, el Worker ni la autenticación. Esto satisface el aislamiento entre disponibilidad Firebird y comunicación SignalR, y deja una futura integración en el protocolo para una etapa dedicada.

Alternativa considerada: publicar un estado Firebird por SignalR ahora. Se descarta porque cambia Contracts y crea un protocolo paralelo no solicitado. Alternativa: un `BackgroundService` periódico propio. Se descarta por introducir monitoreo complejo y riesgo de competir con heartbeats.

### Errores, Dapper y transacciones

Una clasificación interna pequeña con categorías `DatabaseUnavailable`, `DatabaseAuthenticationFailed`, `DatabaseTimeout`, `DatabaseLockConflict`, `DatabaseConstraintViolation`, `DatabaseSchemaMismatch` y `DatabaseUnknown` traducirá excepciones del proveedor. Se evitarán duplicaciones innecesarias entre API y Agent sin agregar proyectos ni acoplarlos entre sí. Las reglas de códigos Firebird se cubrirán con pruebas y cualquier código no reconocido será desconocido. La causa original puede conservarse internamente, pero no se registrará sin sanitizar: mensajes, excepciones internas y propiedades del proveedor pueden contener información de conexión. Los logs y respuestas sólo incluirán datos seguros y nunca secretos ni cadenas completas.

Los vertical slices futuros serán dueños de sus conexiones y límites de transacción. Ejecutarán comandos Dapper asíncronos mediante `CommandDefinition`, con `CancellationToken`, valores parametrizados, alias de columnas y transacción explícita si aplica. Nunca esperarán SignalR con una transacción abierta. No se fijan aún aislamiento ni un administrador de transacciones.

Alternativa considerada: exponer errores del proveedor directamente a API/SignalR. Se descarta porque filtra detalles inestables y dificulta decisiones de recuperación. Alternativa: repositorio genérico o Unit of Work del ERP. Se descarta por no adecuarse a vertical slices ni a operaciones DDL futuras.

### Compatibilidad de paquetes y pruebas

La implementación agregará `FirebirdSql.Data.FirebirdClient` 10.3.4 y `Dapper` 2.1.72 sólo a API y Agent. Se verificará con `dotnet restore` y `dotnet build` sobre .NET 7; ambas versiones ya restauran en los proyectos net7.0 `ElPrado.Data` y `ElPrado.DataFactory`, lo que aporta evidencia previa de compatibilidad en el repositorio.

Las pruebas usarán factorías/sondas sustituibles o conexiones de prueba que fallen controladamente, y no dependerán de un servidor Firebird. Una verificación opcional de integración con Firebird local sólo se ejecutará cuando haya una cadena efímera proporcionada externamente; nunca desde secretos versionados.

## Riesgos / compensaciones

- [Una cadena válida puede apuntar a una base no disponible] → separar validación de configuración y health check bajo demanda; el Agent conserva SignalR.
- [La clasificación por códigos Firebird puede ser incompleta] → categoría desconocida segura, pruebas por familias conocidas y extensión centralizada posterior.
- [El health check puede consumir conexiones repetidamente] → pooling para el caso ordinario, comando mínimo y timeout acotado.
- [Una sesión sin pooling puede dejar contextos de sesión en Firebird] → no usar contextos en esta etapa y documentar limpieza explícita al implementar migraciones.
- [Los paquetes podrían tener un problema de restore en CI] → verificar restore/build net7.0 antes de aceptar la versión; si falla, documentar la incompatibilidad y proponer una alternativa antes de cambiar versiones.

## Plan de migración

1. Agregar paquetes, opciones tipadas, documentación de configuración y validación sin conexiones de arranque.
2. Implementar factorías y clasificador en cada proceso, con pruebas de construcción, apertura cancelada/fallida y variantes de pooling.
3. Implementar la sonda SQL y seleccionar con tags o predicados liveness en `/health` y readiness en `/health/ready`; agregar diagnóstico local del Agent sin tocar SignalR.
4. Ejecutar restore, build y pruebas de API/Agent sin Firebird; si hay una base efímera disponible, ejecutar la prueba de conectividad opcional.
5. Desplegar configurando las cadenas únicamente en el entorno. Rollback: quitar la versión; no hay cambios de esquema, datos ni contexto persistente que revertir.
