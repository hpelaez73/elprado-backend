# Especificación: migraciones-comunicacion-agentes

## Purpose

Proveer comunicación bidireccional autenticada entre la API de Migraciones y cada Agent conectado, con presencia local, Ping/Pong verificable y recuperación segura de conexiones.

## Requirements

### Requirement: Conexión de agente autenticada
La API SHALL exponer `/hubs/agents` sólo para un JWT que satisfaga `AgentOnly`; SHALL derivar la identidad de conexión exclusivamente del `AgentId` validado en el token.

#### Scenario: Agente habilitado se conecta
- **WHEN** un Agent habilitado establece una conexión con token válido
- **THEN** la API acepta la conexión y la asocia exclusivamente con el `AgentId` del JWT

#### Scenario: Identidad no autorizada intenta conectarse
- **WHEN** un administrador, un token inválido o un token vencido intenta usar el Hub
- **THEN** la conexión es rechazada y no se registra como agente conectado

### Requirement: Transporte seguro del token de Hub
La API SHALL aceptar `access_token` sólo para la ruta exacta `/hubs/agents` y sus subrutas SignalR legítimas, incluido `/hubs/agents/negotiate`; SHALL ignorarlo fuera de dichas rutas y no lo registrará.

#### Scenario: Token en negociación o WebSocket legítimo
- **WHEN** el cliente SignalR entrega `access_token` en `/hubs/agents` o `/hubs/agents/negotiate`
- **THEN** la API lo valida para ese Hub sin exponerlo en logs, errores ni ejemplos de proxy

#### Scenario: Token fuera o cerca de la ruta del Hub
- **WHEN** una solicitud ajena a las rutas legítimas, incluyendo una ruta con prefijo ambiguo, contiene `access_token`
- **THEN** ese valor no se usa como credencial Bearer

### Requirement: Presencia local de agentes conectados
La API SHALL mantener presencia local por `AgentId`, estado y hora UTC de conexión, sin exponer ConnectionId, tokens, secretos ni un inventario persistente de instalaciones.

#### Scenario: Conexión y desconexión ordinarias
- **WHEN** un agente autenticado se conecta y luego se desconecta
- **THEN** aparece durante la conexión y deja de aparecer al desconectarse

#### Scenario: Registro vacío
- **WHEN** no hay conexiones activas en el proceso de la API
- **THEN** la consulta de presencia devuelve una colección vacía

### Requirement: Reemplazo atómico de conexiones duplicadas
La API SHALL mantener como máximo una conexión vigente por `AgentId`; SHALL invalidar atómicamente la sesión anterior antes de solicitar su cierre cooperativo, y una desconexión tardía no SHALL afectar a la sesión nueva.

#### Scenario: Segunda conexión del mismo agente
- **WHEN** un `AgentId` ya conectado establece una nueva conexión autenticada
- **THEN** la nueva conexión queda vigente y la anterior queda inhabilitada antes de recibir la señal de cierre

#### Scenario: Desconexión tardía de conexión reemplazada
- **WHEN** la conexión reemplazada informa su desconexión después del reemplazo
- **THEN** la presencia de la conexión nueva permanece sin cambios

### Requirement: Operaciones sólo desde sesión vigente y habilitada
La API SHALL verificar en cada operación de aplicación recibida desde el Hub que la conexión sigue vigente para su `AgentId` y que éste continúa habilitado; SHALL rechazar callbacks de sesiones antiguas o revocadas.

#### Scenario: Pong de conexión antigua
- **WHEN** una conexión reemplazada envía un Pong pendiente o tardío
- **THEN** la API lo rechaza y no completa el Ping de la conexión vigente

#### Scenario: Operación tras revocación
- **WHEN** una conexión revocada envía una operación de aplicación
- **THEN** la API no ejecuta ni confirma la operación

### Requirement: Consulta administrativa de agentes
La API SHALL exponer `GET /agents` protegido por `AdminOnly`, que devuelva los agentes conectados con `AgentId`, estado y hora UTC de conexión, independiente del transporte.

#### Scenario: Administrador consulta presencia
- **WHEN** un administrador autenticado solicita `GET /agents`
- **THEN** recibe HTTP 200 con la colección actual sin ConnectionId, tokens ni secretos

#### Scenario: Agente consulta presencia administrativa
- **WHEN** un Agent autenticado solicita `GET /agents`
- **THEN** recibe HTTP 403

### Requirement: Ping/Pong administrativo correlacionado
La API SHALL exponer `POST /agents/{agentId}/ping` bajo `AdminOnly`, usando correlación y un timeout configurable de 10 segundos por defecto, limitado entre 1 y 60 segundos; Ping/Pong de aplicación SHALL ser distinto del keep-alive del transporte.

#### Scenario: Pong correcto
- **WHEN** un administrador inicia Ping para un agente conectado y recibe Pong antes del timeout
- **THEN** responde HTTP 200 con `correlationId`, `requestedAtUtc`, `respondedAtUtc`, `receivedAtUtc` y `roundTripMs`

#### Scenario: Agente no conectado
- **WHEN** un administrador inicia Ping para un `AgentId` sin conexión vigente
- **THEN** responde HTTP 404 sin revelar información de credenciales

#### Scenario: Timeout de Ping
- **WHEN** no llega un Pong válido antes del límite configurado
- **THEN** responde HTTP 504 y no desconecta automáticamente al Agent

#### Scenario: Ping no autorizado
- **WHEN** el endpoint se invoca sin token válido o con token de Agent
- **THEN** responde HTTP 401 o HTTP 403 según corresponda

### Requirement: Medición local de latencia
La API SHALL calcular `roundTripMs` exclusivamente con un reloj monotónico local; los timestamps UTC del Ping, Pong y recepción serán informativos y no SHALL intervenir en el cálculo de latencia.

#### Scenario: Reloj del Agent desalineado
- **WHEN** el `respondedAtUtc` del Agent difiere de la hora de la API
- **THEN** `roundTripMs` se calcula con el reloj monotónico de la API y permanece independiente de esa diferencia

### Requirement: Cliente Agent resiliente y terminal por motivo
El Agent SHALL reutilizar su token en memoria y sólo reconectará automáticamente ante pérdida transitoria; una sesión reemplazada o credenciales revocadas SHALL entrar en estado terminal sin reconexión inmediata, y la detención del servicio SHALL cerrar controladamente.

#### Scenario: Pérdida transitoria de conexión
- **WHEN** la API se reinicia o se pierde conectividad temporalmente
- **THEN** el Agent reintenta con backoff acotado, jitter y sin intentos simultáneos

#### Scenario: Sesión reemplazada
- **WHEN** el Agent recibe el cierre cooperativo por reemplazo
- **THEN** detiene esa sesión y no intenta reconectar automáticamente de manera inmediata

#### Scenario: Credenciales inválidas o revocadas
- **WHEN** la conexión o renovación falla por credenciales inválidas o revocadas
- **THEN** el Agent no reintenta agresivamente y registra un diagnóstico sin secretos

#### Scenario: Detención del servicio
- **WHEN** el host del Agent inicia su detención
- **THEN** cancela reintentos y cierra la conexión de forma controlada

### Requirement: Revocación de conexiones activas
La API SHALL impedir nuevas conexiones de un agente revocado y, al recibir un cambio de configuración, SHALL invalidar atómicamente su presencia antes de iniciar el cierre cooperativo de su sesión vigente.

#### Scenario: Revocación concurrente con el alta
- **WHEN** un agente es revocado entre la autorización del handshake y el registro de su conexión
- **THEN** el alta no permanece vigente, el Hub aborta la conexión y una baja condicional no elimina una conexión posterior

#### Scenario: Revocación concurrente con Ping/Pong
- **WHEN** un Agent conectado se revoca mientras existe un Ping pendiente o un Pong en tránsito
- **THEN** la API elimina la presencia, rechaza el callback y no concede operaciones posteriores de esa sesión

#### Scenario: Fuente sin recarga dinámica
- **WHEN** el registro de agentes procede de una fuente que requiere reinicio para aplicar cambios
- **THEN** la revocación de conexiones se hace efectiva tras el reinicio o redespliegue documentado de la API

### Requirement: Observabilidad segura y alcance local
La API y el Agent SHALL registrar conexión, desconexión, reemplazo, revocación, Ping, Pong, timeout y reintentos sin incluir Authorization, access tokens, secretos, hashes ni ConnectionId; la presencia SHALL representar sólo el proceso local.

#### Scenario: Diagnóstico de comunicación
- **WHEN** ocurre una conexión, desconexión, reemplazo, reintento o timeout
- **THEN** se registra un evento operacional sin credenciales, token ni query string sensible

#### Scenario: Reinicio de la API
- **WHEN** se reinicia el proceso de la API
- **THEN** su registro de presencia se vacía y los Agent vuelven a conectarse sólo si la causa de cierre es transitoria

### Requirement: Espera de reconexión según fallos consecutivos
El Agent SHALL calcular la espera progresiva según los fallos consecutivos desde la última conexión establecida. Una conexión establecida SHALL reiniciar esa espera a su valor base. La espera SHALL conservar su máximo y su variación aleatoria, y SHALL NOT alterar los estados terminales por reemplazo, credenciales rechazadas o detención.

#### Scenario: Pérdida después de una conexión establecida
- **WHEN** el Agent se conecta tras uno o más fallos y luego pierde la conexión por una causa transitoria
- **THEN** la primera espera de reconexión parte del valor base, sin acumular los fallos anteriores a esa conexión

#### Scenario: Fallos consecutivos
- **WHEN** fallan varios intentos seguidos sin establecer una conexión
- **THEN** la espera crece progresivamente hasta su máximo configurado

#### Scenario: Cierre terminal
- **WHEN** la sesión es reemplazada o sus credenciales se rechazan después de una conexión establecida
- **THEN** el Agent entra en estado terminal y no aplica la espera de reconexión
