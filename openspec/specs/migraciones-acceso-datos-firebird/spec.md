# migraciones-acceso-datos-firebird Specification

## Purpose

Proveer a la API y a cada Agent acceso Firebird aislado, configurable y diagnosticable, sin introducir todavía operaciones funcionales de migración.

## Requirements

### Requirement: Acceso Firebird aislado por proceso
La API SHALL acceder sólo a su repositorio central y cada Agent SHALL acceder sólo a su base local configurada. Ningún proceso SHALL aceptar ni recibir cadenas de conexión desde comandos remotos, ni comunicar directamente bases entre instalaciones.

#### Scenario: API consulta el repositorio central
- **WHEN** una operación de la API requiere conectividad de datos
- **THEN** usa exclusivamente la configuración local `ConnectionStrings:MigrationRepository`

#### Scenario: Agent conectado a la API
- **WHEN** un Agent se conecta o recibe comunicación por SignalR
- **THEN** no transmite ni recibe su cadena `ConnectionStrings:LocalDatabase`

### Requirement: Configuración Firebird validada y externa
API y Agent SHALL obtener sus cadenas de conexión y timeouts desde configuración externa, validarán valores requeridos y rangos antes de operar y admitirán las variables `ConnectionStrings__MigrationRepository` y `ConnectionStrings__LocalDatabase`. No SHALL versionar credenciales reales.

#### Scenario: Configuración válida
- **WHEN** el proceso recibe una cadena no vacía y timeouts positivos válidos
- **THEN** queda habilitado para crear conexiones bajo demanda sin abrir una conexión durante el registro de servicios

#### Scenario: Configuración ausente o inválida
- **WHEN** falta la cadena requerida o un timeout no es válido
- **THEN** el proceso informa explícitamente el error de configuración sin exponer la cadena ni credenciales

### Requirement: Conexiones Firebird de duración acotada
Cada operación de datos SHALL recibir una conexión nueva ya abierta de manera asíncrona, cancelable y liberable, sin conexiones globales compartidas. Las conexiones ordinarias SHALL usar pooling; el Agent SHALL poder abrir una sesión dedicada sin pooling derivada de la misma configuración local.

#### Scenario: Apertura cancelada o fallida
- **WHEN** se cancela o falla la apertura de una conexión
- **THEN** la conexión parcial queda liberada y el error se propaga clasificado sin registrar secretos

#### Scenario: Sesión dedicada del Agent
- **WHEN** una futura operación de migración solicita una sesión dedicada
- **THEN** obtiene una conexión local sin pooling, sin requerir una segunda cadena de conexión ni ejecutar todavía DDL o contextos de sesión

### Requirement: Convenciones seguras de acceso a datos
Las operaciones de datos SHALL ser asíncronas, parametrizadas y cancelables; definirán explícitamente sus límites transaccionales y liberarán conexiones y transacciones. No SHALL mantener una transacción abierta mientras esperan SignalR ni modificar configuraciones estáticas globales del mapeador de datos.

#### Scenario: Operación dentro de transacción
- **WHEN** un caso de uso ejecuta comandos que requieren transacción
- **THEN** entrega explícitamente la misma transacción a sus comandos y la completa o libera dentro del límite del caso de uso

#### Scenario: Consulta mapeada
- **WHEN** una consulta devuelve columnas para un tipo C#
- **THEN** usa parámetros para sus valores y alias SQL explícitos para las propiedades resultantes

### Requirement: Diagnóstico de conectividad Firebird
API y Agent SHALL comprobar la disponibilidad de su respectiva base mediante `SELECT 1 FROM RDB$DATABASE`, distinguiéndola de la liveness del proceso y de la futura compatibilidad del motor SQL. No SHALL comprobar aún tablas, procedimientos ni triggers del motor de migraciones.

#### Scenario: Base de datos disponible
- **WHEN** la consulta básica concluye correctamente antes del timeout de comando
- **THEN** la disponibilidad Firebird se informa como saludable y la API responde HTTP 200 en `GET /health/ready` anónimo

#### Scenario: Base de datos temporalmente inaccesible
- **WHEN** la consulta básica falla por conexión, autenticación, timeout u otro error de acceso
- **THEN** la API responde HTTP 503 en `GET /health/ready` anónimo y el Agent informa localmente la indisponibilidad sin credenciales mientras SignalR continúa o se recupera independientemente

### Requirement: Clasificación extensible de errores de datos
Los diagnósticos de acceso a datos SHALL clasificar como mínimo indisponibilidad, autenticación fallida, timeout, conflicto de bloqueo, violación de restricción, incompatibilidad de esquema y error desconocido. La clasificación SHALL conservar la causa técnica para diagnóstico seguro sin filtrar credenciales ni cadenas completas.

#### Scenario: Error conocido de Firebird
- **WHEN** una operación recibe un error identificable del proveedor
- **THEN** expone la categoría de acceso a datos correspondiente para el consumidor interno y registra un diagnóstico seguro

#### Scenario: Error no clasificado
- **WHEN** una operación recibe un error que no coincide con categorías conocidas
- **THEN** lo clasifica como error desconocido sin ocultar el fallo ni revelar secretos
