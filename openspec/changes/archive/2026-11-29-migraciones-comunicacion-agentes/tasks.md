# Tareas

## 1. Contratos y configuración compartida

- [x] 1.1 Agregar DTOs de Ping, Pong y resultado con `correlationId`, `requestedAtUtc`, `respondedAtUtc`, `receivedAtUtc` y `roundTripMs`, sin ConnectionId, token ni secreto; verificar serialización JSON y contratos.
- [x] 1.2 Agregar opciones validadas con timeout Ping de 10 s y rango 1–60 s, reutilizando backoff/jitter; verificar `ValidateOnStart` para límites inválidos.
- [x] 1.3 Agregar las referencias oficiales SignalR compatibles con .NET 7 en API, Agent y proyectos de pruebas que las requieran; verificar `dotnet restore` de los cuatro proyectos en alcance.

## 2. Registro local y ciclo de vida en la API

- [x] 2.1 Implementar `IAgentConnectionRegistry` singleton thread-safe en `ElPrado.Migraciones.Api` con alta, baja condicional, consulta y DTO público de presencia; verificar prueba unitaria de registro, listado vacío y hora UTC.
- [x] 2.2 Implementar sustitución atómica por `AgentId`, invalidando antes del cierre cooperativo y con compare-and-remove; verificar desconexión tardía y ausencia de reemplazos en cadena.
- [x] 2.3 Verificar conexión vigente y agente habilitado en toda operación del Hub, incluido Pong; verificar que una sesión desplazada o revocada no confirma Ping.
- [x] 2.4 Suscribir la presencia a cambios de `IOptionsMonitor<MigrationAuthenticationOptions>` para invalidar y cerrar agentes revocados; comprobar habilitación antes y después del alta con baja condicional, probar la carrera entre autorización, alta y revocación con monitor mutable y conservar el comportamiento documentado para fuentes sin reload.

## 3. Hub, autenticación y administración de la API

- [x] 3.1 Configurar `OnMessageReceived` para `access_token` sólo en `/hubs/agents` y `/hubs/agents/negotiate` mediante coincidencia exacta; verificar rechazo fuera y en prefijos ambiguos.
- [x] 3.2 Ajustar protección HTTPS/WSS y Serilog request logging para `/hubs/agents`, redactando `access_token` y evitando query strings sensibles en errores; verificar con sink de prueba que tokens, Authorization, secretos y hashes no aparecen en logs.
- [x] 3.3 Implementar `AgentsHub` delgado en `/hubs/agents`, protegido con `AgentOnly`, que derive el `AgentId` de `Context.User` y delegue conexión, desconexión, cancelación y excepciones al registry/servicios; verificar que un `AgentId` enviado por cliente no altera la identidad registrada.
- [x] 3.4 Implementar `GET /agents` protegido con `AdminOnly` y una respuesta independiente de SignalR; verificar HTTP 200 para admin, HTTP 403 para Agent y ausencia de ConnectionId/tokens/secretos.
- [x] 3.5 Implementar Ping/Pong y `POST /agents/{agentId}/ping`; verificar 200 Pong, 404 ausente, 504 timeout, limpieza de correlaciones y que timeout no desconecta.
- [x] 3.6 Medir `roundTripMs` con reloj monotónico local de API; verificar independencia de la hora reportada por el Agent.
- [x] 3.7 Ampliar pruebas API para autorización del Hub, conexión/desconexión, reemplazo, revocación durante conexión, listado administrativo, Ping/Pong, timeout y logs seguros, ejecutando `dotnet test tests/ElPrado.Migraciones.Api.Tests/ElPrado.Migraciones.Api.Tests.csproj`.

## 4. Cliente SignalR y Worker del Agent

- [x] 4.1 Implementar un servicio de conexión SignalR propietario de una única `HubConnection`, configurado con `AccessTokenProvider` que reutilice `IAgentTokenProvider`; verificar que no persiste token ni duplica la autenticación HTTP.
- [x] 4.2 Integrar el servicio en `AgentWorker` para inicio, cancelación, `StopAsync` y `DisposeAsync` controlados; verificar pruebas de arranque, detención y ausencia de conexiones pendientes.
- [x] 4.3 Implementar reconexión sólo para pérdida transitoria, fallo inicial y agotamiento; verificar backoff/jitter, sin concurrencia y respeto de cancelación.
- [x] 4.4 Modelar cierres terminales `Replaced`, `CredentialsRejected` y `Stopping`; verificar que reemplazo no reconecta, revocación no reintenta agresivamente y la detención es controlada.
- [x] 4.5 Registrar handlers de Ping y cierre cooperativo en el Agent para responder Pong con la correlación original y detener conexiones reemplazadas/revocadas; verificar respuesta a Ping y que no se incorpora un sistema genérico de comandos ni sondeo periódico.
- [x] 4.6 Ampliar pruebas Agent para conexión autenticada, uso/renovación de token, reconexión, fallo inicial, detención, Ping/Pong, credenciales inválidas y redacción de logs; ejecutar `dotnet test tests/ElPrado.Migraciones.Agent.Tests/ElPrado.Migraciones.Agent.Tests.csproj`.

## 5. Integración y verificación final

- [x] 5.1 Crear una prueba de integración SignalR real con API Kestrel local y cliente .NET 7, configuración efímera y sin Firebird/Seq/red externa; verificar handshake `AgentOnly`, `GET /agents`, Ping/Pong y desconexión.
- [x] 5.2 Ejecutar `openspec validate migraciones-comunicacion-agentes --strict`, `dotnet build ElPradoWeb.sln` y los proyectos xUnit en alcance; documentar únicamente fallos ajenos al change si los hubiera.
- [x] 5.3 Verificar manualmente en un entorno local HTTPS controlado un Agent habilitado, reemplazo de conexión, Ping administrativo y revocación; confirmar que el registro es local al proceso y que no se registran credenciales ni access tokens.

## Seguimiento del flujo

- Archivar el change sólo después de completar la implementación, revisión y verificaciones del proyecto.
