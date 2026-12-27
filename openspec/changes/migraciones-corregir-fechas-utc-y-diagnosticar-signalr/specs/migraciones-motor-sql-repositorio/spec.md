# Delta de especificación

## ADDED Requirements

### Requirement: Fechas en hora local de Argentina en el repositorio central
Las fechas del repositorio central SHALL representar la hora local de Argentina, y SHALL NOT identificarse como UTC en nombres de columnas, dominios ni parámetros. El servidor SHALL tener configurada la zona horaria de Argentina. Cuando una fecha obligatoria se omite, SHALL asignarse la hora local del servidor.

#### Scenario: Fecha generada
- **WHEN** el repositorio genera una fecha de alta, creación, confirmación, resolución, registro o actualización
- **THEN** el valor almacenado coincide con la hora de Argentina de la operación, con tolerancia de un segundo

#### Scenario: Nombres instalados
- **WHEN** se inspecciona el catálogo de una instalación nueva
- **THEN** ninguna columna, dominio ni parámetro del repositorio contiene el sufijo `_UTC`

#### Scenario: Restauración de un backup
- **WHEN** se respalda y restaura la base
- **THEN** las fechas almacenadas son idénticas a las originales

### Requirement: Intercambio de fechas con .NET en el repositorio central
Un componente .NET que lea o escriba estas fechas SHALL convertirlas entre UTC y la zona horaria de Argentina de forma explícita, sin depender de la zona del equipo donde se ejecuta.

#### Scenario: Ida y vuelta de una fecha informada
- **WHEN** un componente .NET registra un instante UTC como fecha de aplicación o de detección y luego lo lee
- **THEN** la base contiene la hora de Argentina de ese instante y la lectura recupera el instante original, con la precisión de Firebird

### Requirement: Fechas anteriores al contrato en el repositorio central
Los registros de una base instalada antes de este contrato SHALL permanecer sin conversión ni corrección automática. La presencia de columnas con sufijo `_UTC` SHALL identificar esa instalación.

#### Scenario: Base anterior
- **WHEN** se inspecciona una base instalada con la versión anterior
- **THEN** sus columnas `_UTC` la identifican y sus registros permanecen sin cambios

## MODIFIED Requirements

### Requirement: Publicación durable y consolidación independiente
El repositorio SHALL registrar cada publicación central confirmada en `DB_PUBLICACIONES_MIGRACIONES` con operación única, script único, origen, autor, fecha en hora local de Argentina y consolidación `PENDIENTE` o `CONSOLIDADA`. SHALL registrar sus auditorías de origen en `DB_PUBLICACIONES_AUDITORIAS`, únicas por operación y auditoría. La ejecución por entorno SHALL conservarse separadamente y la reconciliación SHALL permanecer fuera de alcance.

#### Scenario: Interrupción tras la confirmación central
- **WHEN** se confirma la publicación central y falla la comunicación antes de la consolidación local
- **THEN** permanece una operación durable pendiente que puede identificarse sin crear un segundo script

#### Scenario: Consolidación válida
- **WHEN** la misma operación confirma su consolidación local
- **THEN** el repositorio registra únicamente la transición permitida de `PENDIENTE` a `CONSOLIDADA` sin alterar el contenido oficial
