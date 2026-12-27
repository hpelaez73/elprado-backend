# Delta de especificación

## ADDED Requirements

### Requirement: Espera de reconexión según fallos consecutivos
El Agent SHALL calcular la espera progresiva según los fallos consecutivos desde la última conexión establecida. Una conexión establecida SHALL reiniciar esa espera a su valor base. La espera SHALL conservar su máximo y su variación aleatoria, y los estados terminales SHALL seguir sin reconectar.

#### Scenario: Pérdida después de una conexión establecida
- **WHEN** el Agent se conecta tras uno o más fallos y luego pierde la conexión por una causa transitoria
- **THEN** la primera espera de reconexión parte del valor base, sin acumular los fallos anteriores a esa conexión

#### Scenario: Fallos consecutivos
- **WHEN** fallan varios intentos seguidos sin establecer una conexión
- **THEN** la espera crece progresivamente hasta su máximo configurado

#### Scenario: Cierre terminal
- **WHEN** la sesión es reemplazada o sus credenciales se rechazan después de una conexión establecida
- **THEN** el Agent no intenta reconectar
