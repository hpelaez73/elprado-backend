# Spec Delta

## MODIFIED Requirements

### Requirement: Diagnóstico de salud de la API
La API de Migraciones MUST exponer `GET /health` mediante el mecanismo estándar de Health Checks. MUST responder HTTP 200 cuando la aplicación y el repositorio Firebird estén saludables, y HTTP 503 cuando el proceso o dicho repositorio estén unhealthy. La liveness del proceso y la disponibilidad Firebird MUST poder distinguirse sin comprobar SignalR ni la compatibilidad del motor SQL de migraciones.

#### Scenario: Aplicación saludable
- **WHEN** la API se encuentra operativa, el repositorio Firebird responde la consulta básica de conectividad y se solicita `GET /health`
- **THEN** responde HTTP 200 mediante el endpoint estándar de Health Checks

#### Scenario: Repositorio Firebird no disponible
- **WHEN** la aplicación permanece operativa pero el repositorio Firebird no puede completar la comprobación de conectividad
- **THEN** `GET /health` responde HTTP 503 sin cambiar su ruta ni requerir autenticación

#### Scenario: Estado unhealthy
- **WHEN** el mecanismo de Health Checks informa un estado unhealthy, incluido el repositorio Firebird u otra comprobación
- **THEN** `GET /health` responde HTTP 503
