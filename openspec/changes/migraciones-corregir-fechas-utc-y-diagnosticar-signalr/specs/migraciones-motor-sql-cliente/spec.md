# Delta de especificación

## ADDED Requirements

### Requirement: Fechas en hora local de Argentina en el motor cliente
Las fechas del motor cliente SHALL representar la hora local de Argentina, y SHALL NOT identificarse como UTC en nombres de columnas, dominios ni parámetros. El servidor SHALL tener configurada la zona horaria de Argentina. Cuando una fecha obligatoria se omite, SHALL asignarse la hora local del servidor.

#### Scenario: Fecha generada
- **WHEN** el motor genera una fecha de auditoría, bloqueo, historial, registro o actualización
- **THEN** el valor almacenado coincide con la hora de Argentina de la operación, con tolerancia de un segundo

#### Scenario: Nombres instalados
- **WHEN** se inspecciona el catálogo de una instalación nueva
- **THEN** ninguna columna, dominio ni parámetro del motor contiene el sufijo `_UTC`

#### Scenario: Auditoría de un DDL directo
- **WHEN** un usuario confirma un DDL auditable desde cualquier herramienta
- **THEN** su auditoría contiene la hora de Argentina del evento

#### Scenario: Restauración de un backup
- **WHEN** se respalda y restaura la base
- **THEN** las fechas almacenadas son idénticas a las originales

### Requirement: Intercambio de fechas con .NET en el motor cliente
Un componente .NET que lea o escriba estas fechas SHALL convertirlas entre UTC y la zona horaria de Argentina de forma explícita, sin depender de la zona del equipo donde se ejecuta.

#### Scenario: Ida y vuelta de una fecha informada
- **WHEN** un componente .NET registra un instante UTC como fecha de aplicación y luego lo lee
- **THEN** la base contiene la hora de Argentina de ese instante y la lectura recupera el instante original, con la precisión de Firebird

### Requirement: Fechas anteriores al contrato en el motor cliente
Los registros de una base instalada antes de este contrato SHALL permanecer sin conversión ni corrección automática. La presencia de columnas con sufijo `_UTC` SHALL identificar esa instalación.

#### Scenario: Base anterior
- **WHEN** se inspecciona una base instalada con la versión anterior
- **THEN** sus columnas `_UTC` la identifican y sus registros permanecen sin cambios
