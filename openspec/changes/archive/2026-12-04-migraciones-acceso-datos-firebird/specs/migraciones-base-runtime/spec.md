# Spec Delta

## MODIFIED Requirements

### Requirement: Diagnóstico de salud de la API
La API de Migraciones MUST exponer `GET /health` anónimo mediante Health Checks estándar para liveness sin dependencias externas. MUST responder HTTP 200 cuando el proceso esté saludable y HTTP 503 si su comprobación de liveness está unhealthy. `GET /health/ready` MUST ser anónimo y comprobar la disponibilidad del repositorio Firebird, sin comprobar SignalR ni la compatibilidad del motor SQL.

#### Scenario: Aplicación saludable
- **WHEN** la API se encuentra operativa y se solicita `GET /health`
- **THEN** responde HTTP 200 mediante el endpoint estándar de Health Checks

#### Scenario: Repositorio Firebird no disponible
- **WHEN** la aplicación permanece operativa pero el repositorio Firebird no puede completar la comprobación de conectividad
- **THEN** `GET /health` responde HTTP 200 y `GET /health/ready` responde HTTP 503 sin requerir autenticación

#### Scenario: Repositorio Firebird disponible
- **WHEN** el repositorio responde la consulta básica y se solicita `GET /health/ready`
- **THEN** responde HTTP 200 sin requerir autenticación

#### Scenario: Estado unhealthy
- **WHEN** una comprobación de liveness informa un estado unhealthy
- **THEN** `GET /health` responde HTTP 503
